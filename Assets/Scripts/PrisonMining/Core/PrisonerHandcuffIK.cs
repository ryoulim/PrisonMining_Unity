using UnityEngine;
using DG.Tweening;

namespace PrisonMining.Core
{
    /// <summary>
    /// 수갑 활성화 시 두 팔의 Two-Bone IK를 LateUpdate에서 수행합니다.
    /// Animator 이후에 실행되므로 애니메이션과 자연스럽게 블렌딩됩니다.
    ///
    /// 씬 설정:
    ///   upperArmLeft/Right  : upper_arm.L / upper_arm.R
    ///   forearmLeft/Right   : forearm.L / forearm.R
    ///   handBoneLeft/Right  : hand.L / hand.R
    ///   ikTargetLeft/Right  : 수갑 오브젝트 하위의 IK 목표 Transform
    ///   hintLeft/Right      : 팔꿈치 방향 힌트 (선택, 없으면 현재 팔꿈치 방향 유지)
    /// </summary>
    public class PrisonerHandcuffIK : MonoBehaviour
    {
        [Header("팔 본 체인 - 왼쪽")]
        public Transform upperArmLeft;
        public Transform forearmLeft;
        public Transform handBoneLeft;

        [Header("팔 본 체인 - 오른쪽")]
        public Transform upperArmRight;
        public Transform forearmRight;
        public Transform handBoneRight;

        [Header("IK 타겟 (수갑 자식)")]
        public Transform ikTargetLeft;
        public Transform ikTargetRight;

        [Header("팔꿈치 힌트 (선택)")]
        public Transform hintLeft;
        public Transform hintRight;

        [Header("설정")]
        [Tooltip("IK weight 전환 시간 (초)")]
        public float activateDuration = 0.4f;

        [Range(0f, 1f)]
        public float weight = 0f;

        // ─────────────────────────────────────────

        private void LateUpdate()
        {
            if (weight <= 0.001f) return;

            if (upperArmLeft  != null && forearmLeft  != null && handBoneLeft  != null && ikTargetLeft  != null)
                SolveTwoBoneIK(upperArmLeft,  forearmLeft,  handBoneLeft,  ikTargetLeft.position,  hintLeft,  weight);

            if (upperArmRight != null && forearmRight != null && handBoneRight != null && ikTargetRight != null)
                SolveTwoBoneIK(upperArmRight, forearmRight, handBoneRight, ikTargetRight.position, hintRight, weight);
        }

        /// <summary>weight 를 0 → 1 로 트윈합니다.</summary>
        public void Activate()
        {
            DOTween.To(() => weight, v => weight = v, 1f, activateDuration)
                .SetEase(Ease.OutCubic);
        }

        /// <summary>weight 를 1 → 0 으로 트윈합니다.</summary>
        public void Deactivate()
        {
            DOTween.To(() => weight, v => weight = v, 0f, activateDuration)
                .SetEase(Ease.InCubic);
        }

        // ─────────────────────────────────────────
        // Two-Bone IK 솔버
        // ─────────────────────────────────────────

        /// <summary>
        /// upperArm → forearm → hand 체인을 targetPos 로 향하도록 회전시킵니다.
        /// weight 로 현재 손 위치와 목표 위치를 블렌딩합니다.
        /// </summary>
        private static void SolveTwoBoneIK(
            Transform upperArm, Transform forearm, Transform hand,
            Vector3 targetPos, Transform hint, float weight)
        {
            // weight 블렌딩: 현재 손 위치와 목표 사이 보간
            Vector3 blendedTarget = Vector3.Lerp(hand.position, targetPos, weight);

            Vector3 rootPos    = upperArm.position;
            float   upperLen   = Vector3.Distance(rootPos, forearm.position);
            float   lowerLen   = Vector3.Distance(forearm.position, hand.position);
            float   totalLen   = upperLen + lowerLen;

            Vector3 toTarget = blendedTarget - rootPos;
            float   dist     = Mathf.Clamp(toTarget.magnitude, 0.001f, totalLen * 0.9999f);
            Vector3 toTargetNorm = toTarget / dist;

            // ── 팔꿈치 힌트 방향 계산 ──
            Vector3 hintDir;
            if (hint != null)
            {
                hintDir = hint.position - rootPos;
            }
            else
            {
                // 현재 forearm 위치를 기반으로 자연스러운 힌트 방향 유지
                Vector3 mid = forearm.position;
                hintDir = mid - rootPos - Vector3.Dot(mid - rootPos, toTargetNorm) * toTargetNorm;
                if (hintDir.sqrMagnitude < 0.0001f)
                    hintDir = Vector3.Cross(toTargetNorm, upperArm.right);
            }

            // 목표 방향 수직 성분만 추출
            hintDir = hintDir - Vector3.Dot(hintDir, toTargetNorm) * toTargetNorm;
            if (hintDir.sqrMagnitude < 0.0001f)
                hintDir = Vector3.Cross(toTargetNorm, Vector3.up);
            hintDir.Normalize();

            // ── 코사인 법칙으로 팔꿈치 각도 ──
            float cosAngle = (upperLen * upperLen + dist * dist - lowerLen * lowerLen)
                             / (2f * upperLen * dist);
            cosAngle = Mathf.Clamp(cosAngle, -1f, 1f);
            float angle = Mathf.Acos(cosAngle);

            // 새 팔꿈치 월드 위치
            Vector3 newForearmPos = rootPos
                + toTargetNorm * (upperLen * Mathf.Cos(angle))
                + hintDir      * (upperLen * Mathf.Sin(angle));

            // ── 상완 회전: forearm 이 newForearmPos 로 ──
            Vector3 curUpperDir = (forearm.position - rootPos).normalized;
            Vector3 newUpperDir = (newForearmPos    - rootPos).normalized;
            if (curUpperDir.sqrMagnitude > 0.0001f && newUpperDir.sqrMagnitude > 0.0001f)
            {
                Quaternion r = Quaternion.FromToRotation(curUpperDir, newUpperDir);
                upperArm.rotation = r * upperArm.rotation;
            }

            // ── 전완 회전: hand 가 blendedTarget 으로 ──
            Vector3 curForearmDir = (hand.position    - forearm.position).normalized;
            Vector3 newForearmDir = (blendedTarget    - forearm.position).normalized;
            if (curForearmDir.sqrMagnitude > 0.0001f && newForearmDir.sqrMagnitude > 0.0001f)
            {
                Quaternion r = Quaternion.FromToRotation(curForearmDir, newForearmDir);
                forearm.rotation = r * forearm.rotation;
            }
        }
    }
}
