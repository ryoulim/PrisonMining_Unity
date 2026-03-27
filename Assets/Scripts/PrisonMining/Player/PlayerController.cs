using System.Collections.Generic;
using UnityEngine;
using PrisonMining.Core;
using PrisonMining.UI;
using PrisonMining.MapObjects;
using PlayerNS = PrisonMining.Player;

namespace PrisonMining
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(PlayerNS.PlayerToolController))]
    public class PlayerController : MonoBehaviour
    {
        /// <summary>GameManager.Player 브리지를 통한 접근. 기존 호출부 변경 불필요.</summary>
        public static PlayerController Instance => GameManager.Player;

        public float moveSpeed = 5f;
        private Rigidbody rb;

        private PlayerNS.PlayerInventory _inventory;
        private Animator animator;
        private PlayerNS.PlayerToolController _toolController;
        private bool isMining = false;

        [Header("Mining")]
        [SerializeField] private FloatingMaxText _maxNotifier;

        private float _continuousHitTimer = 0f;
        private readonly List<RockNode> _targetBuffer = new();

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }

        private void Start()
        {
            animator = GetComponentInChildren<Animator>();
            _inventory = PlayerNS.PlayerInventory.Instance;
            _toolController = GetComponent<PlayerNS.PlayerToolController>();

            if (animator != null)
            {
                var receiver = animator.gameObject.GetComponent<AnimationEventReceiver>();
                if (receiver == null) receiver = animator.gameObject.AddComponent<AnimationEventReceiver>();
                receiver.playerController = this;
            }
        }

        private void Update()
        {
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
            float horizontal = VirtualJoystick.Instance ? VirtualJoystick.Instance.Horizontal : Input.GetAxis("Horizontal");
            float vertical   = VirtualJoystick.Instance ? VirtualJoystick.Instance.Vertical   : Input.GetAxis("Vertical");

            Vector3 camForward = Camera.main.transform.forward; camForward.y = 0; camForward.Normalize();
            Vector3 camRight   = Camera.main.transform.right;   camRight.y   = 0; camRight.Normalize();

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
            var tool = _toolController?.CurrentTool;
            if (tool == null || tool.continuousHit)
                return;

            tool.GetNearestRockAtHitZone(_targetBuffer);
            ApplyHit(_targetBuffer);
        }

        // ─────────────────────────────────────────
        // 내부 유틸리티
        // ─────────────────────────────────────────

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
