using UnityEngine;
using DG.Tweening;
using PrisonMining.Player;
using PrisonMining.UI;

namespace PrisonMining.Core
{
    /// <summary>
    /// 게임 전역 상태 관리. 프로젝트의 유일한 싱글턴.
    /// 모든 서브 매니저 참조를 보유하며 정적 브리지 프로퍼티를 통해 접근을 제공합니다.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        // ──────────────────────────────────────────────────────────────────────
        // 서브 매니저 참조 (인스펙터 미연결 시 Awake에서 자동 탐색)
        // ──────────────────────────────────────────────────────────────────────

        [Header("Managers")]
        [SerializeField] private SoundManager      _sound;
        [SerializeField] private ObjectPoolManager _pool;
        [SerializeField] private PrisonManager     _prison;
        [SerializeField] private FacilityManager   _facility;
        [SerializeField] private GameViewModel     _viewModel;
        [SerializeField] private VirtualJoystick   _joystick;
        [SerializeField] private Jail              _jail;
        [SerializeField] private PlayerInventory   _inventory;
        [SerializeField] private PlayerController  _player;

        // ──────────────────────────────────────────────────────────────────────
        // 정적 브리지 프로퍼티 — 기존 XXX.Instance 호출과 완전히 동일하게 동작
        // ──────────────────────────────────────────────────────────────────────

        public static SoundManager      Sound     => Instance?._sound;
        public static ObjectPoolManager Pool      => Instance?._pool;
        public static PrisonManager     Prison    => Instance?._prison;
        public static FacilityManager   Facility  => Instance?._facility;
        public static GameViewModel     ViewModel => Instance?._viewModel;
        public static VirtualJoystick   Joystick  => Instance?._joystick;
        public static Jail              TheJail   => Instance?._jail;
        public static PlayerInventory   Inventory => Instance?._inventory;
        public static PlayerController  Player    => Instance?._player;

        // ──────────────────────────────────────────────────────────────────────
        // 게임 종료 UI
        // ──────────────────────────────────────────────────────────────────────

        [Header("게임 종료 UI")]
        [Tooltip("화면 전체를 덮는 블러/오버레이 CanvasGroup (alpha 0 → 1)")]
        [SerializeField] private CanvasGroup _blurOverlay;

        [Tooltip("게임 결과를 보여줄 UI RectTransform (scale 0 → 1)")]
        [SerializeField] private RectTransform _resultUI;

        [Tooltip("블러 오버레이 페이드인 시간 (초)")]
        public float overlayFadeDuration = 0.4f;

        [Tooltip("결과 UI 스케일 애니메이션 시간 (초)")]
        public float uiScaleDuration = 0.5f;

        [Tooltip("블러 페이드 후 결과 UI 등장까지 추가 대기 시간 (초)")]
        public float uiScaleDelay = 0.1f;

        private bool _gameOver;

        // ──────────────────────────────────────────────────────────────────────

#if UNITY_EDITOR
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) GameOver();
        }
#endif

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            Application.targetFrameRate = 60;

            // 인스펙터 미연결 시 씬에서 자동 탐색
            if (_sound     == null) _sound     = FindObjectOfType<SoundManager>();
            if (_pool      == null) _pool      = FindObjectOfType<ObjectPoolManager>();
            if (_prison    == null) _prison    = FindObjectOfType<PrisonManager>();
            if (_facility  == null) _facility  = FindObjectOfType<FacilityManager>();
            if (_viewModel == null) _viewModel = FindObjectOfType<GameViewModel>();
            if (_joystick  == null) _joystick  = FindObjectOfType<VirtualJoystick>();
            if (_jail      == null) _jail      = FindObjectOfType<Jail>();
            if (_inventory == null) _inventory = FindObjectOfType<PlayerInventory>();
            if (_player    == null) _player    = FindObjectOfType<PlayerController>();
        }

        // ──────────────────────────────────────────────────────────────────────
        // 공개 API
        // ──────────────────────────────────────────────────────────────────────

        /// <summary>
        /// 게임을 종료합니다.
        /// 1) Time.timeScale = 0 으로 게임을 정지
        /// 2) 블러 오버레이를 페이드인
        /// 3) 결과 UI를 스케일 팝인 애니메이션으로 표시
        /// </summary>
        public void GameOver()
        {
            if (_gameOver) return;
            _gameOver = true;

            Time.timeScale = 0f;
            Sound?.PlayOneShot("GameOverUIPopup");

            // 블러 오버레이 페이드인
            if (_blurOverlay != null)
            {
                _blurOverlay.gameObject.SetActive(true);
                _blurOverlay.alpha = 0f;
                _blurOverlay
                    .DOFade(1f, overlayFadeDuration)
                    .SetUpdate(true);                // timeScale 무시
            }

            // 결과 UI 팝인
            if (_resultUI != null)
            {
                _resultUI.gameObject.SetActive(true);
                _resultUI.localScale = Vector3.zero;
                _resultUI
                    .DOScale(Vector3.one, uiScaleDuration)
                    .SetEase(Ease.OutBack)
                    .SetDelay(overlayFadeDuration + uiScaleDelay)
                    .SetUpdate(true);                // timeScale 무시
            }
        }
    }
}
