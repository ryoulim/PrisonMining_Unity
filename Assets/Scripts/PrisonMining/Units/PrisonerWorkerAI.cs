using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using PrisonMining.MapObjects;
using PrisonMining.Player;
using PrisonMining.Core;

namespace PrisonMining.Units
{
    /// <summary>
    /// 죄수 워커 AI.
    /// 근처 바위를 행(Row) 우선으로 탐색해 채굴하고, 광석을 oreDestination으로 날립니다.
    /// 채굴 타격 판정은 애니메이션 이벤트(MineHit)로 발생합니다.
    /// PurchaseZone.onPurchaseComplete → Activate() 를 드래그 연결하세요.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(PlayerToolController))]
    public class PrisonerWorkerAI : MonoBehaviour
    {
        // ─────────────────────────────────────────
        // 인스펙터
        // ─────────────────────────────────────────

        [Header("이동")]
        [Tooltip("이동 속도")]
        public float moveSpeed = 3f;
        [Tooltip("이 거리 이내면 바위에 도착한 것으로 간주")]
        public float stopDistance = 1.2f;

        [Header("타깃 탐색")]
        [Tooltip("바위 탐색 반경")]
        public float searchRadius = 30f;
        [Tooltip("같은 Z 행으로 묶는 허용 오차")]
        public float rowTolerance = 1.5f;
        [Tooltip("시야 방향 우선 가중치 (0 = 꺼짐, 1 = 강함). 앞쪽 바위를 우선 선택합니다.")]
        [Range(0f, 1f)]
        public float forwardBias = 0.4f;
        [Tooltip("탐색 재시도 간격 (초)")]
        public float searchInterval = 0.5f;

        [Header("활성화 애니메이션")]
        [Tooltip("활성화 시 스케일 팝인 시간 (초)")]
        public float activateDuration = 0.4f;

        [Header("애니메이션")]
        [Tooltip("Animator 전체 재생 속도 배율. 1=기본, 0.5=절반, 2=2배속. 플레이어와 차별화에 사용.")]
        public float animationSpeed = 0.8f;

        [Header("채굴")]
        [Tooltip("타격 1회당 가하는 데미지. 기본 HP=3 기준으로 2로 설정하면 2회에 파괴.")]
        public int miningDamage = 2;

        [Header("광석 스폰")]
        [Tooltip("채굴된 광석이 날아갈 ItemStackDisplay (Ore to HandCuff 하위 스택)")]
        public ItemStackDisplay oreDestination;
        [Tooltip("ObjectPoolManager 에 등록된 광석 풀 키")]
        public string orePoolKey = "Ore";
        [Tooltip("광석 스폰 스케일 애니메이션 시간 (초)")]
        public float oreSpawnDuration = 0.3f;

        // ─────────────────────────────────────────
        // 내부 상태
        // ─────────────────────────────────────────

        private enum State { Idle, MovingToRock, Mining }

        private Rigidbody _rb;
        private Animator  _animator;

        private State    _state      = State.Idle;
        private RockNode _targetRock;
        private float    _searchTimer;

        private readonly List<RockNode> _rockBuffer = new();

        // ─────────────────────────────────────────
        // Unity 생명주기
        // ─────────────────────────────────────────

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.constraints    = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            _rb.interpolation  = RigidbodyInterpolation.Interpolate;
        }

        private void Start()
        {
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null)
            {
                _animator.speed = animationSpeed;

                var receiver = _animator.gameObject.GetComponent<WorkerAnimationEventReceiver>();
                if (receiver == null) receiver = _animator.gameObject.AddComponent<WorkerAnimationEventReceiver>();
                receiver.worker = this;
            }

            // 죄수 일꾼의 도구는 MineZone 여부와 무관하게 항상 활성화
            GetComponent<PlayerToolController>().SetToolActive(true);
        }

        private void Update()
        {
            // AI는 서버/호스트에서만 돌림. 리모트 클라는 NetworkTransform으로 위치만 복제.
            if (!PrisonMining.Network.NetAuthority.IsServerOrOffline) return;

            switch (_state)
            {
                case State.Idle:
                    _searchTimer += Time.deltaTime;
                    if (_searchTimer >= searchInterval)
                    {
                        _searchTimer = 0f;
                        FindAndSetTarget();
                    }
                    break;

                case State.MovingToRock:
                    if (!ValidateTarget()) break;
                    if (HorizontalDist(_targetRock.transform.position) <= stopDistance)
                        SetState(State.Mining);
                    break;

                case State.Mining:
                    if (!ValidateTarget()) break;
                    // 범위 벗어났으면 다시 이동
                    if (HorizontalDist(_targetRock.transform.position) > stopDistance * 1.6f)
                    {
                        SetState(State.MovingToRock);
                        break;
                    }
                    TickMining();
                    break;
            }
        }

        private void FixedUpdate()
        {
            if (!PrisonMining.Network.NetAuthority.IsServerOrOffline) return;
            if (_state == State.MovingToRock && _targetRock != null)
                PhysicsMove(_targetRock.transform.position);
        }

        // ─────────────────────────────────────────
        // 공개 API
        // ─────────────────────────────────────────

        /// <summary>PurchaseZone.onPurchaseComplete에 드래그 연결하세요.</summary>
        public void Activate()
        {
            gameObject.SetActive(true);
            transform.localScale = Vector3.zero;
            transform.DOScale(Vector3.one, activateDuration).SetEase(Ease.OutBack);
        }

        /// <summary>
        /// 애니메이션 이벤트(MineHit)에 의해 호출됩니다.
        /// WorkerAnimationEventReceiver가 Animator 이벤트를 받아 이 메서드로 중계합니다.
        /// </summary>
        public void MineHit()
        {
            if (_state != State.Mining || _targetRock == null) return;
            if (_targetRock.IsEmerging) return;

            Vector3 rockPos = _targetRock.transform.position;
            bool destroyed = _targetRock.TakeDamage(miningDamage, 1f / 5f);

            if (destroyed && oreDestination != null)
                SpawnOreAt(rockPos);
        }

        // ─────────────────────────────────────────
        // 타깃 탐색
        // ─────────────────────────────────────────

        private void FindAndSetTarget()
        {
            _rockBuffer.Clear();

            var allRocks = FindObjectsByType<RockNode>(FindObjectsSortMode.None);
            foreach (var rock in allRocks)
            {
                if (rock == null || !rock.gameObject.activeSelf) continue;
                if (rock.IsEmerging) continue;
                if (HorizontalDist(rock.transform.position) > searchRadius) continue;
                _rockBuffer.Add(rock);
            }

            if (_rockBuffer.Count == 0) return;

            // ── 1. 가장 가까운 Z 행 찾기 ──
            float myZ = transform.position.z;
            float nearestRowZ    = _rockBuffer[0].transform.position.z;
            float nearestRowDist = Mathf.Abs(nearestRowZ - myZ);

            foreach (var rock in _rockBuffer)
            {
                float d = Mathf.Abs(rock.transform.position.z - myZ);
                if (d < nearestRowDist)
                {
                    nearestRowDist = d;
                    nearestRowZ    = rock.transform.position.z;
                }
            }

            // ── 2. 해당 행 내에서 시야 보정 후 가장 가까운 바위 ──
            RockNode best     = null;
            float    bestScore = float.MaxValue;

            foreach (var rock in _rockBuffer)
            {
                if (Mathf.Abs(rock.transform.position.z - nearestRowZ) > rowTolerance) continue;

                float dist = HorizontalDist(rock.transform.position);
                Vector3 dir = (rock.transform.position - transform.position).normalized;
                float fov   = Vector3.Dot(transform.forward, dir);
                float score = dist * (1f - fov * forwardBias);

                if (score < bestScore)
                {
                    bestScore = score;
                    best      = rock;
                }
            }

            if (best != null)
            {
                _targetRock = best;
                SetState(State.MovingToRock);
            }
        }

        // ─────────────────────────────────────────
        // 채굴 로직
        // ─────────────────────────────────────────

        private void TickMining()
        {
            // 타격 방향으로 계속 회전 (실제 채굴은 MineHit 애니메이션 이벤트에서 처리)
            FaceTarget(_targetRock.transform.position);
        }

        private void SpawnOreAt(Vector3 worldPos)
        {
            if (ObjectPoolManager.Instance == null) return;

            var ore = ObjectPoolManager.Instance.Get(orePoolKey, worldPos, Quaternion.identity);
            if (ore == null) return;

            Vector3 targetScale = ObjectPoolManager.Instance.GetDefaultScale(orePoolKey);
            ore.transform.localScale = Vector3.zero;

            ore.transform.DOScale(targetScale, oreSpawnDuration)
                .SetEase(Ease.OutBack)
                .OnComplete(() =>
                {
                    if (ore != null && oreDestination != null)
                        oreDestination.Add(ore);
                });
        }

        // ─────────────────────────────────────────
        // 이동
        // ─────────────────────────────────────────

        private void PhysicsMove(Vector3 target)
        {
            Vector3 dir = target - _rb.position;
            dir.y = 0f;
            float dist = dir.magnitude;
            if (dist < 0.01f) return;
            dir /= dist;

            if (dist > stopDistance * 0.8f)
            {
                _rb.MovePosition(_rb.position + dir * moveSpeed * Time.fixedDeltaTime);
                Quaternion rot = Quaternion.LookRotation(dir);
                _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, rot, 15f * Time.fixedDeltaTime));
            }
        }

        private void FaceTarget(Vector3 target)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(dir);
        }

        // ─────────────────────────────────────────
        // 유틸리티
        // ─────────────────────────────────────────

        private bool ValidateTarget()
        {
            if (_targetRock != null && _targetRock.gameObject.activeSelf)
                return true;
            SetState(State.Idle);
            return false;
        }

        private void SetState(State newState)
        {
            _state = newState;

            if (newState == State.Idle) _targetRock = null;

            if (_animator != null)
            {
                _animator.SetBool("IsMoving", newState == State.MovingToRock);
                _animator.SetBool("IsMining", newState == State.Mining);
            }
        }

        private float HorizontalDist(Vector3 target)
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            return d.magnitude;
        }
    }
}
