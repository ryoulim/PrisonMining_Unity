using UnityEngine;
using DG.Tweening;

namespace PrisonMining.Core
{
    /// <summary>
    /// 감옥 문. Y축 회전으로 열림/닫힘을 표현합니다.
    /// pivotOffset으로 공전 기준점(경첩 위치)을 조절할 수 있습니다.
    /// API: OpenDoor() / CloseDoor()
    /// </summary>
    public class JailDoor : MonoBehaviour
    {
        [Header("회전")]
        [Tooltip("문이 열릴 때 Y축 회전 각도 (도)")]
        public float openAngle = 90f;

        [Tooltip("공전 기준점으로 사용할 Transform. 이 오브젝트의 위치를 경첩 위치로 사용합니다.")]
        public Transform pivot;

        [Tooltip("열림/닫힘 애니메이션 시간 (초)")]
        public float animDuration = 0.5f;
        public Ease openEase  = Ease.OutCubic;
        public Ease closeEase = Ease.InCubic;

        // ─────────────────────────────────────────

        private bool    _isOpen;
        private Tweener _tween;
        private Vector3 _initialWorldPos;
        private float   _currentAngle;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            _initialWorldPos = transform.position;
        }

        // ─────────────────────────────────────────
        // 공개 API
        // ─────────────────────────────────────────

        public void OpenDoor()
        {
            if (_isOpen) return;
            _isOpen = true;
            AnimateTo(openAngle, openEase);
        }

        public void CloseDoor()
        {
            if (!_isOpen) return;
            _isOpen = false;
            AnimateTo(0f, closeEase);
        }

        // ─────────────────────────────────────────
        // 내부
        // ─────────────────────────────────────────

        private void AnimateTo(float targetAngle, Ease ease)
        {
            _tween?.Kill();
            float from = _currentAngle;

            // 트윈 시작 시점에 피벗 위치를 한 번만 캐싱.
            // pivot이 문의 자식이면 문이 이동할 때 pivot.position도 같이 바뀌므로
            // 매 프레임 읽으면 기준점이 달라져 날아가는 버그가 발생한다.
            Vector3 cachedPivot = pivot != null ? pivot.position : _initialWorldPos;

            _tween = DOVirtual
                .Float(from, targetAngle, animDuration, angle => ApplyRotation(angle, cachedPivot))
                .SetEase(ease);
        }

        private void ApplyRotation(float angle, Vector3 pivotWorld)
        {
            _currentAngle = angle;

            Vector3 fromPivotToDoor = _initialWorldPos - pivotWorld;
            Vector3 rotated         = Quaternion.Euler(0f, angle, 0f) * fromPivotToDoor;

            transform.position         = pivotWorld + rotated;
            transform.localEulerAngles = new Vector3(0f, angle, 0f);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (pivot == null) return;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(pivot.position, 0.15f);
            Gizmos.DrawLine(transform.position, pivot.position);
        }
#endif
    }
}
