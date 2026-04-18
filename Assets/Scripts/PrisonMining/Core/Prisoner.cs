using System;
using UnityEngine;
using DG.Tweening;
using Random = UnityEngine.Random;

namespace PrisonMining.Core
{
    /// <summary>
    /// 죄수 개별의 상태와 이동(대기열/경로순회), 애니메이션을 담당합니다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Prisoner : MonoBehaviour
    {
        public enum State { Spawning, InQueue, MovingToPrison, InJail }
        public State currentState = State.Spawning;

        public float walkSpeed     = 2f;
        public float rotationSpeed = 10f;

        public int TotalRequiredHandcuffs { get; private set; }
        public event Action OnFulfilled;

        public int requiredHandcuffs;

        [Header("UI")]
        [SerializeField] private ItemCounter _itemCounter;

        [Header("수갑")]
        [Tooltip("비활성 상태로 배치된 수갑 자식 오브젝트")]
        [SerializeField] private GameObject _handcuffGO;
        [Tooltip("수갑 IK 컴포넌트")]
        [SerializeField] private PrisonerHandcuffIK _handcuffIK;
        [Tooltip("수갑 등장 스케일 애니메이션 시간 (초)")]
        [SerializeField] private float _handcuffAppearDuration = 0.35f;

        private Animator  _animator;
        private Rigidbody _rb;

        private Vector3   _targetPosition;
        private Vector3[] _pathPositions;          // Transform[] 대신 Vector3[] 사용
        private int       _currentWaypointIndex;

        // ─────────────────────────────────────────

        private void Awake()
        {
            // FixedUpdate에서 Rigidbody.MovePosition으로 이동 → Interpolate 권장
            _rb = GetComponent<Rigidbody>();
            if (_rb != null)
            {
                _rb.isKinematic   = true;
                _rb.interpolation = RigidbodyInterpolation.Interpolate;
            }
        }

        public void Initialize()
        {
            _animator             = GetComponentInChildren<Animator>();
            requiredHandcuffs     = Random.Range(2, 5);
            TotalRequiredHandcuffs = requiredHandcuffs;
            _itemCounter?.Initialize(requiredHandcuffs);
        }

        public void SetQueueTarget(Vector3 targetPos)
        {
            currentState    = State.InQueue;
            _targetPosition = targetPos;
        }

        /// <summary>
        /// 수속 완료 후 경로를 따라 감옥으로 이동합니다.
        /// waypoints 마지막에 jailSlotPosition(감옥 내 배정 위치)이 자동 추가됩니다.
        /// </summary>
        public void ReleaseToPath(Transform[] waypoints, Vector3 jailSlotPosition)
        {
            currentState           = State.MovingToPrison;
            _currentWaypointIndex  = 0;

            int baseLen = waypoints != null ? waypoints.Length : 0;
            _pathPositions = new Vector3[baseLen + 1];
            for (int i = 0; i < baseLen; i++)
                _pathPositions[i] = waypoints[i].position;
            _pathPositions[baseLen] = jailSlotPosition;

            _targetPosition = _pathPositions[0];
        }

        /// <summary>현재 목표 위치에 도달했는지 여부 (XZ 거리 0.1f 이하)</summary>
        public bool HasReachedTarget()
        {
            Vector3 cur = transform.position; cur.y = 0f;
            Vector3 tgt = _targetPosition;    tgt.y = 0f;
            return Vector3.Distance(cur, tgt) <= 0.1f;
        }

        private void FixedUpdate()
        {
            if (currentState == State.InJail) return;
            MoveTowardsTarget();
        }

        private void MoveTowardsTarget()
        {
            Vector3 cur = _rb.position;    cur.y = 0f;
            Vector3 tgt = _targetPosition; tgt.y = 0f;
            float dist  = Vector3.Distance(cur, tgt);

            // 목표 도달 시 다음 웨이포인트로 전환하고 같은 스텝에서 이동 재개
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

        public void DecreaseRequiredHandcuffs(int amount)
        {
            requiredHandcuffs = Mathf.Max(0, requiredHandcuffs - amount);
            _itemCounter?.SetCount(requiredHandcuffs);
            if (requiredHandcuffs == 0)
            {
                HideHandcuffUI();
                ActivateHandcuff();
                OnFulfilled?.Invoke();
            }
        }

        private void ActivateHandcuff()
        {
            if (_handcuffGO == null) return;

            _handcuffGO.SetActive(true);
            _handcuffGO.transform.localScale = Vector3.zero;
            _handcuffGO.transform
                .DOScale(Vector3.one, _handcuffAppearDuration)
                .SetEase(Ease.OutBack);

            _handcuffIK?.Activate();
        }

        public void HideHandcuffUI()
        {
            if (_itemCounter != null)
                _itemCounter.gameObject.SetActive(false);
        }
    }
}
