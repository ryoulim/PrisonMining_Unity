using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace PrisonMining.Player
{
    /// <summary>
    /// 양팔 IK를 외부에서 켜고 끌 수 있는 컴포넌트.
    ///
    /// EnableIK(leftSource, rightSource) 호출 시:
    ///   - 매 프레임 leftSource/rightSource의 position·rotation을
    ///     constraint target으로 복사 → 드릴 프리팹 내 Transform을 넘기면
    ///     손이 해당 위치/방향을 따라갑니다.
    ///
    /// transitionSpeed: IK weight 0↔1 전환 속도 (Lerp 배율).
    ///   8 ≈ 약 0.125~0.2초 안에 전환 완료. 클수록 팔이 즉각 이동.
    /// </summary>
    public class PlayerArmIK : MonoBehaviour
    {
        [Header("IK Constraints")]
        public TwoBoneIKConstraint leftArmConstraint;
        public TwoBoneIKConstraint rightArmConstraint;

        [Header("수갑 IK Targets")]
        [Tooltip("수갑 보유 시 왼팔이 향할 타겟 Transform (Player 하위에 배치)")]
        public Transform handcuffIKTargetLeft;
        [Tooltip("수갑 보유 시 오른팔이 향할 타겟 Transform (Player 하위에 배치)")]
        public Transform handcuffIKTargetRight;

        [Header("설정")]
        [Tooltip("IK weight 전환 속도 (Lerp 배율). 8 ≈ 0.125초 전환.")]
        public float transitionSpeed = 8f;

        private Transform _sourceLeft;
        private Transform _sourceRight;
        private float     _targetWeight;
        private bool      _handcuffMode;

        // ─────────────────────────────────────────
        // Public API

        /// <summary>
        /// IK 활성화. 매 프레임 leftSource / rightSource 의 position·rotation 을 따라갑니다.
        /// 드릴 인스턴스의 MiningTool.ikTargetLeft/Right 를 넘겨주세요.
        /// 수갑 모드 중에는 호출해도 무시됩니다.
        /// </summary>
        public void EnableIK(Transform leftSource, Transform rightSource)
        {
            if (_handcuffMode) return;   // 수갑 IK가 우선
            _sourceLeft  = leftSource;
            _sourceRight = rightSource;
            SetRotationWeight(1f);
            _targetWeight = 1f;
        }

        /// <summary>IK 비활성화. 팔이 애니메이션 원래 자세로 복귀합니다.
        /// 수갑 모드 중에는 호출해도 무시됩니다.</summary>
        public void DisableIK()
        {
            if (_handcuffMode) return;   // 수갑 IK가 우선
            _sourceLeft   = null;
            _sourceRight  = null;
            _targetWeight = 0f;
        }

        /// <summary>
        /// 수갑 IK 모드 전환.
        /// active=true  → handcuffIKTarget 을 소스로 IK 강제 활성화 (MineZone 무관).
        /// active=false → 수갑 IK 해제. 이후 EnableIK/DisableIK 가 정상 동작합니다.
        /// </summary>
        public void SetHandcuffMode(bool active)
        {
            _handcuffMode = active;
            if (active)
            {
                _sourceLeft  = handcuffIKTargetLeft;
                _sourceRight = handcuffIKTargetRight;
                SetRotationWeight(1f);
                _targetWeight = 1f;
            }
            else
            {
                // 수갑 모드 해제 시 소스·weight 초기화 — PlayerToolController가 도구 IK 복원
                _sourceLeft   = null;
                _sourceRight  = null;
                _targetWeight = 0f;
            }
        }

        // ─────────────────────────────────────────

        private void Update()
        {
            // source가 있으면 constraint target을 매 프레임 동기화
            var leftTarget  = leftArmConstraint  != null ? leftArmConstraint.data.target  : null;
            var rightTarget = rightArmConstraint != null ? rightArmConstraint.data.target : null;

            if (_sourceLeft  != null && leftTarget  != null)
                leftTarget.SetPositionAndRotation(_sourceLeft.position,  _sourceLeft.rotation);
            if (_sourceRight != null && rightTarget != null)
                rightTarget.SetPositionAndRotation(_sourceRight.position, _sourceRight.rotation);

            // weight 부드럽게 전환
            float dt = transitionSpeed * Time.deltaTime;
            if (leftArmConstraint  != null)
                leftArmConstraint.weight  = Mathf.Lerp(leftArmConstraint.weight,  _targetWeight, dt);
            if (rightArmConstraint != null)
                rightArmConstraint.weight = Mathf.Lerp(rightArmConstraint.weight, _targetWeight, dt);
        }

        private void SetRotationWeight(float w)
        {
            if (leftArmConstraint != null)
            {
                var d = leftArmConstraint.data;
                d.targetRotationWeight = w;
                leftArmConstraint.data = d;
            }
            if (rightArmConstraint != null)
            {
                var d = rightArmConstraint.data;
                d.targetRotationWeight = w;
                rightArmConstraint.data = d;
            }
        }
    }
}
