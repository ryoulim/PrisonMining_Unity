using UnityEngine;
using Unity.Netcode;
using DG.Tweening;
using PrisonMining.Player;
using PrisonMining.UI;

namespace PrisonMining.Core
{
    /// <summary>
    /// 게임 전역 상태 관리 (네트워크 환경).
    ///
    /// [학습 포인트 — 싱글톤 + NetworkBehaviour 혼합]
    /// 이 매니저는 씬에 하나만 존재하고, 모든 클라이언트가 동일하게 갖고 있습니다.
    /// NetworkObject가 붙어 있고 In-Scene Placed NetworkObject 로 취급되면
    /// 서버/클라 간 RPC 통신이 가능해집니다.
    ///
    /// 역할:
    ///  - 씬의 여러 매니저에 대한 정적 브리지(기존 코드 호환)
    ///  - 로컬 오너 Player/Inventory 등록/해제
    ///  - GameOver 브로드캐스트 (ClientRpc)
    /// </summary>
    public class GameManager : NetworkBehaviour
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

        // ── 로컬 오너 Player / Inventory (네트워크 스폰 시 등록) ────────────────
        private PlayerController _localPlayer;
        private PlayerInventory  _localInventory;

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

        /// <summary>로컬(내) 인벤토리. 네트워크 스폰 전에는 null.</summary>
        public static PlayerInventory   Inventory => Instance?._localInventory;
        /// <summary>로컬(내) 플레이어 컨트롤러. 네트워크 스폰 전에는 null.</summary>
        public static PlayerController  Player    => Instance?._localPlayer;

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
            // 디버그 단축키: 1 누르면 GameOver. 서버에서만 처리.
            if (IsServer && Input.GetKeyDown(KeyCode.Alpha1)) GameOver();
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
        }

        // ──────────────────────────────────────────────────────────────────────
        // 로컬 플레이어 등록
        //
        // PlayerController.OnNetworkSpawn 에서 IsOwner일 때만 호출.
        // 기존에 싱글톤으로 접근하던 많은 코드(HUD, Backpack, GoalArrow 등)가
        // PlayerInventory.Instance → GameManager.Inventory 경로로 "자기" 인벤토리를
        // 받게 됩니다.
        // ──────────────────────────────────────────────────────────────────────

        public void RegisterLocalPlayer(PlayerController player)
        {
            _localPlayer    = player;
            _localInventory = player != null ? player.GetComponent<PlayerInventory>() : null;

            // 씬 CameraFollow에 로컬 플레이어 연결 (씬 Player가 사라져서 끊어진 참조 복원)
            var cam = Camera.main;
            if (cam != null)
            {
                var follow = cam.GetComponent<CameraFollow>();
                if (follow != null && player != null) follow.target = player.transform;
            }
        }

        public void UnregisterLocalPlayer(PlayerController player)
        {
            if (_localPlayer == player)    _localPlayer    = null;
            if (_localInventory != null && _localInventory.gameObject == player.gameObject)
                _localInventory = null;

            var cam = Camera.main;
            if (cam != null)
            {
                var follow = cam.GetComponent<CameraFollow>();
                if (follow != null && follow.target == player?.transform) follow.target = null;
            }
        }

        // ──────────────────────────────────────────────────────────────────────
        // 공개 API — GameOver
        //
        // [학습 포인트]
        // GameOver는 서버가 판단 → 모든 클라에게 연출 트리거 → 각자 로컬에서 UI 재생.
        // TimeScale = 0 은 각 클라이언트 로컬 효과 (네트워크 전체가 멈추는 건 아님).
        // ──────────────────────────────────────────────────────────────────────

        /// <summary>서버 권위 호출: 게임 종료 판정. 호스트/서버에서만 의미가 있습니다.</summary>
        public void GameOver()
        {
            if (!IsServer) return;
            if (_gameOver) return;
            _gameOver = true;
            GameOverClientRpc();
        }

        /// <summary>모든 클라이언트에게 GameOver 연출 지시.</summary>
        [ClientRpc]
        private void GameOverClientRpc()
        {
            PlayGameOverLocal();
        }

        private void PlayGameOverLocal()
        {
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
                    .SetUpdate(true);
            }
        }
    }
}
