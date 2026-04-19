using UnityEngine;
using DG.Tweening;

namespace PrisonMining.UI
{
    /// <summary>
    /// 플레이어가 일정 시간 조작하지 않으면 지정 UI를 스케일 팝인으로 표시하고,
    /// 조작이 재개되면 스케일 팝아웃으로 숨깁니다.
    ///
    /// 씬 설정:
    ///   - idleUI: 표시/숨김할 RectTransform (기본 비활성 상태로 놓으세요)
    ///   - idleTimeout: 조작 없음 인정 시간 (초)
    /// </summary>
    public class IdleUIController : MonoBehaviour
    {
        [Header("대상 UI")]
        [Tooltip("일정 시간 조작 없을 때 표시할 UI RectTransform")]
        [SerializeField] private RectTransform _idleUI;

        [Header("설정")]
        [Tooltip("이 시간(초) 동안 입력이 없으면 UI를 표시합니다.")]
        [SerializeField] private float _idleTimeout = 5f;

        [Tooltip("UI 등장/퇴장 스케일 애니메이션 시간 (초)")]
        [SerializeField] private float _animDuration = 0.35f;

        private float _idleTimer;
        private bool  _isIdleUIVisible;

        private void Start()
        {
            HideImmediately();
        }

        /// <summary>
        /// 네트워크 환경에서 로컬 오너 플레이어가 스폰된 뒤 씬의 IdleUI를 연결할 때 호출.
        /// 프리팹 인스턴스의 serialized field가 씬 참조를 유지하지 못해 null인 경우 사용.
        /// </summary>
        public void SetIdleUI(RectTransform idleUI)
        {
            _idleUI = idleUI;
            HideImmediately();
        }

        private void HideImmediately()
        {
            if (_idleUI == null) return;
            _idleUI.DOKill();
            _idleUI.localScale = Vector3.zero;
            _idleUI.gameObject.SetActive(false);
            _isIdleUIVisible = false;
            _idleTimer = 0f;
        }

        private void Update()
        {
            if (IsAnyInput())
            {
                _idleTimer = 0f;
                if (_isIdleUIVisible) HideIdleUI();
            }
            else
            {
                _idleTimer += Time.deltaTime;
                if (!_isIdleUIVisible && _idleTimer >= _idleTimeout)
                    ShowIdleUI();
            }
        }

        // ─────────────────────────────────────────

        private bool IsAnyInput()
        {
            if (Input.touchCount > 0) return true;
            if (Input.GetMouseButton(0) || Input.GetMouseButton(1)) return true;
            if (Input.anyKey) return true;

            var joystick = VirtualJoystick.Instance;
            if (joystick != null &&
                (joystick.Horizontal * joystick.Horizontal + joystick.Vertical * joystick.Vertical) > 0.01f) return true;

            return false;
        }

        private void ShowIdleUI()
        {
            if (_idleUI == null || _isIdleUIVisible) return;
            _isIdleUIVisible = true;

            _idleUI.gameObject.SetActive(true);
            _idleUI.localScale = Vector3.zero;
            _idleUI.DOKill();
            _idleUI.DOScale(Vector3.one, _animDuration).SetEase(Ease.OutBack);
        }

        private void HideIdleUI()
        {
            if (_idleUI == null || !_isIdleUIVisible) return;
            _isIdleUIVisible = false;

            _idleUI.DOKill();
            _idleUI.DOScale(Vector3.zero, _animDuration)
                .SetEase(Ease.InBack)
                .OnComplete(() => _idleUI.gameObject.SetActive(false));
        }
    }
}
