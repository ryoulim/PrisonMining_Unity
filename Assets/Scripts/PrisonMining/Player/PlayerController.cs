using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using PrisonMining.Core;
using PrisonMining.UI;
using PrisonMining.MapObjects;
using PlayerNS = PrisonMining.Player;

namespace PrisonMining
{
    /// <summary>
    /// 플레이어 캐릭터 컨트롤러 (NGO).
    ///
    /// [학습 포인트 — NetworkBehaviour 패턴]
    /// ─ MonoBehaviour → NetworkBehaviour 로 바꾸면 이 오브젝트는 네트워크 복제 대상이 됩니다.
    ///   (반드시 프리팹에 NetworkObject 컴포넌트도 함께 붙어야 스폰 가능)
    ///
    /// ─ IsOwner  : "이 클라이언트가 이 오브젝트의 주인인가?"
    ///              PlayerObject로 스폰된 객체는 접속한 그 클라이언트가 Owner.
    ///              입력 읽기, 카메라 설정 등은 IsOwner 에서만 수행.
    ///
    /// ─ IsServer : "이 코드가 서버(Host 포함)에서 돌고 있는가?"
    ///              월드 상호작용 권위(예: 바위 채굴 판정)는 IsServer 에서만.
    ///
    /// ─ 이동 방식: 이 프로젝트는 ClientNetworkTransform + Owner 입력 방식을 씁니다.
    ///    Owner 클라이언트가 자기 캐릭터를 로컬 물리로 움직이고,
    ///    NetworkTransform이 그 위치/회전을 다른 클라이언트들에게 복제.
    ///    (간단하지만 치팅에 약함 — 실제 프로덕션이면 서버 권위 이동 고려)
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(PlayerNS.PlayerToolController))]
    public class PlayerController : NetworkBehaviour
    {
        /// <summary>
        /// [호환용] 로컬 오너의 PlayerController 반환.
        /// 내부적으로 GameManager.Player 와 동일.
        /// </summary>
        public static PlayerController Instance => GameManager.Player;

        public float moveSpeed = 5f;

        [Header("Mining")]
        [SerializeField] private FloatingMaxText _maxNotifier;

        private Rigidbody rb;
        private PlayerNS.PlayerInventory _inventory;
        private Animator animator;
        private PlayerNS.PlayerToolController _toolController;
        private bool isMining = false;

        private float _continuousHitTimer = 0f;
        private readonly List<RockNode> _targetBuffer = new();

        // ─────────────────────────────────────────
        // 라이프사이클
        // ─────────────────────────────────────────

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            _inventory      = GetComponent<PlayerNS.PlayerInventory>();
            _toolController = GetComponent<PlayerNS.PlayerToolController>();
            animator        = GetComponentInChildren<Animator>();
        }

        public override void OnNetworkSpawn()
        {
            // 리모트 플레이어의 Rigidbody는 NetworkTransform이 위치를 가로채기 때문에
            // 물리 시뮬레이션을 끄는 게 충돌/지연 면에서 안전.
            if (!IsOwner && rb != null)
            {
                rb.isKinematic = true;
            }

            // 비-오너 플레이어 인스턴스에서는 "내 입력/UI" 관련 컴포넌트가 돌면 안 됨.
            // 리모트 아바타에 IdleUIController, BackpackDisplay 등이 활성화되면
            // 하나의 씬 UI를 여러 인스턴스가 동시에 건드려 충돌 발생.
            if (!IsOwner)
            {
                DisableLocalOnlyComponents();
            }

            // 카메라/조이스틱/UI는 자기 캐릭터에만 바인딩
            if (IsOwner)
            {
                GameManager.Instance?.RegisterLocalPlayer(this);
                RebindSceneUIRefs();

                if (animator != null)
                {
                    var receiver = animator.gameObject.GetComponent<AnimationEventReceiver>();
                    if (receiver == null) receiver = animator.gameObject.AddComponent<AnimationEventReceiver>();
                    receiver.playerController = this;
                }
            }
        }

        /// <summary>
        /// Player 프리팹을 씬에서 추출할 때 scene 참조(_idleUI 등)가 끊어지므로
        /// Owner 스폰 직후 씬에서 해당 오브젝트를 찾아 다시 연결합니다.
        /// </summary>
        private void RebindSceneUIRefs()
        {
            var idle = GetComponent<PrisonMining.UI.IdleUIController>();
            if (idle != null)
            {
                // 씬의 TouchWait(IdleUI 루트) 탐색
                var touchWait = GameObject.Find("UI/GameObject/TouchWait");
                if (touchWait != null)
                {
                    var rt = touchWait.GetComponent<RectTransform>();
                    if (rt != null) idle.SetIdleUI(rt);
                }
            }
        }

        /// <summary>
        /// 리모트 플레이어 아바타에서 "로컬 전용" 컴포넌트를 비활성화.
        /// 이 컴포넌트들은 씬의 공유 UI(조이스틱, IdleUI 등)를 직접 제어하므로
        /// 여러 Player 인스턴스에서 동시에 돌면 상태가 꼬입니다.
        /// </summary>
        private void DisableLocalOnlyComponents()
        {
            // IdleUI는 씬의 공유 UI를 제어 → 비-오너에서 돌면 씬 UI를 끄고 켜기 충돌 발생 → 비활성화
            var idle = GetComponent<PrisonMining.UI.IdleUIController>();
            if (idle != null) idle.enabled = false;

            // FloatingMaxText는 Owner 전용 알림 UI → 비활성화
            var floating = GetComponent<PrisonMining.UI.FloatingMaxText>();
            if (floating != null) floating.enabled = false;

            // NOTE: BackpackDisplay는 각 플레이어의 등 위에 아이템을 시각화하므로
            //       모든 클라이언트에서 모든 플레이어의 BackpackDisplay가 동작해야
            //       상대 플레이어의 등짐이 보입니다. 비활성화하지 않음.
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner)
                GameManager.Instance?.UnregisterLocalPlayer(this);
        }

        // ─────────────────────────────────────────
        // 입력 (오직 Owner만 수행)
        // ─────────────────────────────────────────

        private void Update()
        {
            if (!IsOwner) return;

            var tool = _toolController?.CurrentTool;
            if (tool == null) return;

            tool.GetRocksInRange(_targetBuffer, transform.position);
            bool canMine = _targetBuffer.Count > 0;

            if (canMine != isMining)
            {
                isMining = canMine;
                if (animator != null) animator.SetBool("IsMining", isMining);
            }

            // 연속 타격 (continuousHit = true인 도구)
            if (tool.continuousHit)
            {
                if (isMining)
                {
                    _continuousHitTimer += Time.deltaTime;
                    if (_continuousHitTimer >= tool.hitInterval)
                    {
                        _continuousHitTimer = 0f;
                        ApplyHit(_targetBuffer);
                    }
                }
                else
                {
                    _continuousHitTimer = 0f;
                }
            }
        }

        private void FixedUpdate()
        {
            // Owner만 자기 캐릭터를 물리 이동. 다른 클라는 NetworkTransform이 위치만 복제.
            if (!IsOwner) return;

            float horizontal = VirtualJoystick.Instance ? VirtualJoystick.Instance.Horizontal : Input.GetAxis("Horizontal");
            float vertical   = VirtualJoystick.Instance ? VirtualJoystick.Instance.Vertical   : Input.GetAxis("Vertical");

            var cam = Camera.main;
            if (cam == null) return;

            Vector3 camForward = cam.transform.forward; camForward.y = 0; camForward.Normalize();
            Vector3 camRight   = cam.transform.right;   camRight.y   = 0; camRight.Normalize();

            Vector3 moveDirection = camForward * vertical + camRight * horizontal;
            if (moveDirection.sqrMagnitude > 1f) moveDirection.Normalize();

            bool isMoving = moveDirection.sqrMagnitude >= 0.01f;

            if (isMoving)
            {
                Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRotation, 15f * Time.fixedDeltaTime));
                rb.MovePosition(rb.position + moveDirection * moveSpeed * Time.fixedDeltaTime);
            }
            else
            {
                rb.angularVelocity = Vector3.zero;
            }

            if (animator != null)
            {
                var currentTool  = _toolController?.CurrentTool;
                bool forceIdle   = currentTool != null && currentTool.forceIdleAnimation
                                   && (_toolController?.IsInMineZone ?? false);
                animator.SetBool("IsMoving", !forceIdle && isMoving);
            }
        }

        // ── Animation Event: 타격 판정 프레임 ──
        public void MineHit()
        {
            if (!IsOwner) return;

            var tool = _toolController?.CurrentTool;
            if (tool == null || tool.continuousHit)
                return;

            tool.GetNearestRockAtHitZone(_targetBuffer);
            ApplyHit(_targetBuffer);
        }

        // ─────────────────────────────────────────
        // 내부 유틸리티
        // ─────────────────────────────────────────

        /// <summary>
        /// 바위 채굴.
        /// Owner 클라이언트에서 로컬 판정 후 RockNode.TakeDamage()를 호출하면
        /// RockNode 쪽에서 IsServer 가드로 서버에서만 실제 파괴를 수행합니다.
        /// (자세한 건 RockNode.cs 참고)
        /// </summary>
        private void ApplyHit(List<RockNode> targets)
        {
            if (targets.Count == 0) return;
            bool inventoryFull = _inventory != null && _inventory.Ores >= _inventory.maxOres;
            if (inventoryFull) _maxNotifier?.Show();
            foreach (var rock in targets)
            {
                if (!inventoryFull && _inventory != null)
                    _inventory.AddOres(1);
                rock.TakeDamage(rock.currentHp);
            }
        }
    }
}
