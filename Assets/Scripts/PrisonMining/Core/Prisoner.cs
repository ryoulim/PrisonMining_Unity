using System;
using UnityEngine;
using Unity.Netcode;
using DG.Tweening;
using Random = UnityEngine.Random;

namespace PrisonMining.Core
{
    /// <summary>
    /// 죄수 개별의 상태와 이동(대기열/경로순회), 애니메이션 (네트워크화).
    ///
    /// [학습 포인트 — 서버 권위 AI + 클라 복제]
    /// ─ 스폰: PrisonerReception이 서버에서만 NetworkObject.Spawn()으로 생성.
    ///          자동으로 모든 클라이언트에 복제됨.
    /// ─ AI : FixedUpdate의 이동 로직은 서버에서만 실행.
    ///          Rigidbody는 서버에서 물리를 돌리고,
    ///          클라이언트는 ClientNetworkTransform으로 위치/회전만 받아 렌더링.
    /// ─ HandcuffIK, ItemCounter, 수갑 스케일 팝인 등 비주얼은 클라에서도 표시돼야 하므로
    ///          NetworkVariable 또는 ClientRpc로 상태/트리거 전달.
    ///
    /// 이 구현은 간단하게 핵심만: requiredHandcuffs를 NetworkVariable로, 활성화 트리거를 ClientRpc로.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Prisoner : NetworkBehaviour
    {
        public enum State { Spawning, InQueue, MovingToPrison, InJail }
        public State currentState = State.Spawning;

        public float walkSpeed     = 2f;
        public float rotationSpeed = 10f;

        public int TotalRequiredHandcuffs { get; private set; }
        /// <summary>서버에서만 발화. 감옥 경로 출발 트리거용.</summary>
        public event Action OnFulfilled;

        [Header("UI")]
        [SerializeField] private ItemCounter _itemCounter;

        [Header("수갑")]
        [Tooltip("비활성 상태로 배치된 수갑 자식 오브젝트")]
        [SerializeField] private GameObject _handcuffGO;
        [Tooltip("수갑 IK 컴포넌트")]
        [SerializeField] private PrisonerHandcuffIK _handcuffIK;
        [Tooltip("수갑 등장 스케일 애니메이션 시간 (초)")]
        [SerializeField] private float _handcuffAppearDuration = 0.35f;

        // 서버 → 클라 동기화 필요한 요구 수갑 수
        private readonly NetworkVariable<int> _requiredHandcuffs =
            new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public int requiredHandcuffs => _requiredHandcuffs.Value;

        private Animator  _animator;
        private Rigidbody _rb;

        private Vector3   _targetPosition;
        private Vector3[] _pathPositions;
        private int       _currentWaypointIndex;

        // ─────────────────────────────────────────

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            if (_rb != null)
            {
                _rb.isKinematic   = true;
                _rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            _animator = GetComponentInChildren<Animator>();
        }

        public override void OnNetworkSpawn()
        {
            _requiredHandcuffs.OnValueChanged += HandleRequiredChanged;
            // 스폰 즉시 카운터 UI 초기화
            if (_itemCounter != null) _itemCounter.Initialize(_requiredHandcuffs.Value);
        }

        public override void OnNetworkDespawn()
        {
            _requiredHandcuffs.OnValueChanged -= HandleRequiredChanged;
        }

        private void HandleRequiredChanged(int prev, int curr)
        {
            _itemCounter?.SetCount(curr);
        }

        // ─────────────────────────────────────────
        // 서버 권위 API
        // ─────────────────────────────────────────

        /// <summary>서버에서만 호출. 초기 요구 수갑 수 결정 + 클라에 복제.</summary>
        public void Initialize()
        {
            if (!IsServer) return;
            int req = Random.Range(2, 5);
            TotalRequiredHandcuffs = req;
            _requiredHandcuffs.Value = req;
        }

        public void SetQueueTarget(Vector3 targetPos)
        {
            if (!IsServer) return;
            currentState    = State.InQueue;
            _targetPosition = targetPos;
        }

        /// <summary>
        /// 수속 완료 후 경로를 따라 감옥으로 이동합니다 (서버 전용).
        /// waypoints 마지막에 jailSlotPosition(감옥 내 배정 위치)이 자동 추가됩니다.
        /// </summary>
        public void ReleaseToPath(Transform[] waypoints, Vector3 jailSlotPosition)
        {
            if (!IsServer) return;

            currentState           = State.MovingToPrison;
            _currentWaypointIndex  = 0;

            int baseLen = waypoints != null ? waypoints.Length : 0;
            _pathPositions = new Vector3[baseLen + 1];
            for (int i = 0; i < baseLen; i++)
                _pathPositions[i] = waypoints[i].position;
            _pathPositions[baseLen] = jailSlotPosition;

            _targetPosition = _pathPositions[0];
        }

        /// <summary>현재 목표 위치에 도달했는지 여부 (XZ 거리 0.1f 이하). 서버 기준.</summary>
        public bool HasReachedTarget()
        {
            Vector3 cur = transform.position; cur.y = 0f;
            Vector3 tgt = _targetPosition;    tgt.y = 0f;
            return Vector3.Distance(cur, tgt) <= 0.1f;
        }

        // ─────────────────────────────────────────
        // 서버 AI 루프
        // ─────────────────────────────────────────

        private void FixedUpdate()
        {
            if (!IsServer) return;                   // 물리/AI는 서버에서만
            if (currentState == State.InJail) return;
            MoveTowardsTarget();
        }

        private void MoveTowardsTarget()
        {
            Vector3 cur = _rb.position;    cur.y = 0f;
            Vector3 tgt = _targetPosition; tgt.y = 0f;
            float dist  = Vector3.Distance(cur, tgt);

            if (dist <= 0.05f)
            {
                if (currentState == State.MovingToPrison && _pathPositions != null)
                {
                    _currentWaypointIndex++;
                    if (_currentWaypointIndex < _pathPositions.Length)
                    {
                        _targetPosition = _pathPositions[_currentWaypointIndex];
                        tgt  = _targetPosition; tgt.y = 0f;
                        dist = Vector3.Distance(cur, tgt);
                    }
                    else
                    {
                        if (PrisonManager.Instance != null)
                            PrisonManager.Instance.AssignJailSlot(this);
                        UpdateAnimator();
                        return;
                    }
                }
                else
                {
                    UpdateAnimator();
                    return;
                }
            }

            if (dist > 0f)
            {
                Vector3 dir  = (tgt - cur).normalized;
                float   step = Mathf.Min(walkSpeed * Time.fixedDeltaTime, dist);
                _rb.MovePosition(_rb.position + dir * step);

                if (dir != Vector3.zero)
                {
                    Quaternion targetRot = Quaternion.LookRotation(dir);
                    _rb.MoveRotation(Quaternion.Slerp(
                        _rb.rotation,
                        targetRot,
                        Time.fixedDeltaTime * rotationSpeed));
                }
            }

            UpdateAnimator();
        }

        private void UpdateAnimator()
        {
            if (_animator == null) return;
            Vector3 cur = transform.position; cur.y = 0f;
            Vector3 tgt = _targetPosition;    tgt.y = 0f;
            float dist  = Vector3.Distance(cur, tgt);
            _animator.SetFloat("Speed", dist > 0.05f ? walkSpeed : 0f);
        }

        // ─────────────────────────────────────────
        // 수갑 감소 — 서버 권위 (플레이어가 수갑 사용 시 서버가 호출)
        // ─────────────────────────────────────────

        /// <summary>서버에서만 호출. 수갑 요구 수 감소 + 0 도달 시 감옥행 트리거.</summary>
        public void DecreaseRequiredHandcuffs(int amount)
        {
            if (!IsServer) return;

            int next = Mathf.Max(0, _requiredHandcuffs.Value - amount);
            _requiredHandcuffs.Value = next;

            if (next == 0)
            {
                HideHandcuffUIClientRpc();
                ActivateHandcuffClientRpc();
                OnFulfilled?.Invoke();
            }
        }

        // ─────────────────────────────────────────
        // 비주얼 트리거 — 서버 → 모든 클라 브로드캐스트
        // ─────────────────────────────────────────

        [ClientRpc]
        private void ActivateHandcuffClientRpc()
        {
            if (_handcuffGO == null) return;

            _handcuffGO.SetActive(true);
            _handcuffGO.transform.localScale = Vector3.zero;
            _handcuffGO.transform
                .DOScale(Vector3.one, _handcuffAppearDuration)
                .SetEase(Ease.OutBack);

            _handcuffIK?.Activate();
        }

        [ClientRpc]
        private void HideHandcuffUIClientRpc()
        {
            if (_itemCounter != null)
                _itemCounter.gameObject.SetActive(false);
        }

        // 기존 공개 API 유지 (서버가 로컬 호출 시)
        public void HideHandcuffUI() => HideHandcuffUIClientRpc();
    }
}
