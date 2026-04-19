using System;
using UnityEngine;
using UnityEngine.Events;
using Unity.Netcode;
using PrisonMining.Player;
using PrisonMining.Core;
using PrisonMining.Network;
using DG.Tweening;

namespace PrisonMining.MapObjects
{
    /// <summary>
    /// 구매 처리 컴포넌트 (네트워크 동기화).
    ///
    /// [학습 포인트 — NetworkVariable 진행률 + 완료 ClientRpc]
    /// ─ 서버만 _paidAmount(NetworkVariable) 를 증가시킴
    /// ─ 모든 클라가 OnValueChanged로 진행률 표시 갱신
    /// ─ 완료 시점에 CompleteClientRpc로 스케일 아웃 + 콜백을 모든 클라에 동시 재생
    /// </summary>
    [RequireComponent(typeof(SolidCanvasZone))]
    public class PurchaseZone : NetworkBehaviour
    {
        [Header("구매 조건")]
        public long purchaseCost = 0;

        [Header("이벤트")]
        [Tooltip("구매 완료 시 실행할 콜백. 리워드 컴포넌트의 Execute()를 드래그로 연결하세요.")]
        public UnityEvent onPurchaseComplete;

        [Header("사라짐 애니메이션")]
        public float disappearDuration = 0.4f;

        [Header("지불 연출")]
        [SerializeField] private float _baseTickInterval = 0.125f;

        // ── 네트워크 복제 상태 (서버만 쓰기) ────────────────
        private readonly NetworkVariable<long> _netPaidAmount =
            new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _netIsPurchased =
            new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public bool IsPurchased => _netIsPurchased.Value;

        /// <summary>서버에서만 발화.</summary>
        public event Action OnPurchased;
        /// <summary>모든 클라에서 완료 애니메이션 종료 시 발화.</summary>
        public event Action OnDisappeared;

        private TriggerProxy    _trigger;
        private ItemCounter     _itemCounter;
        private float _tickTimer;
        private PlayerController _playerInside;

        private void Awake()
        {
            _itemCounter = GetComponentInChildren<ItemCounter>(true);
        }

        private void OnEnable()
        {
            _trigger = GetComponent<TriggerProxy>();
            if (Application.isPlaying)
            {
                _trigger.OnEnter += HandleEnter;
                _trigger.OnExit  += HandleExit;
            }

            _tickTimer = 0f;
            _playerInside = null;
            if (_itemCounter != null)
            {
                _itemCounter.gameObject.SetActive(true);
                _itemCounter.SetProgress(0f);
            }
        }

        private void OnDisable()
        {
            _playerInside = null;
        }

        public override void OnNetworkSpawn()
        {
            _netPaidAmount.OnValueChanged += OnPaidAmountReplicated;
            // 접속 시 현재 진행률 즉시 반영
            UpdateLocalProgress(_netPaidAmount.Value);
        }

        public override void OnNetworkDespawn()
        {
            _netPaidAmount.OnValueChanged -= OnPaidAmountReplicated;

            if (_trigger != null)
            {
                _trigger.OnEnter -= HandleEnter;
                _trigger.OnExit  -= HandleExit;
            }
        }

        private void OnPaidAmountReplicated(long prev, long curr) => UpdateLocalProgress(curr);

        private void UpdateLocalProgress(long paidAmount)
        {
            if (_itemCounter != null && purchaseCost > 0)
                _itemCounter.SetProgress(paidAmount / (float)purchaseCost);
        }

        private void Update()
        {
            if (!NetAuthority.IsServerOrOffline) return;
            if (_playerInside == null || _netIsPurchased.Value || purchaseCost <= 0) return;

            var moneyStack = GetMoneyStack(_playerInside);
            float tickInterval = moneyStack != null
                ? moneyStack.GetScaledDuration(_baseTickInterval)
                : _baseTickInterval;

            _tickTimer += Time.deltaTime;
            while (_tickTimer >= tickInterval && !_netIsPurchased.Value)
            {
                _tickTimer -= tickInterval;
                ProcessPayTick(moneyStack, _playerInside);
            }
        }

        private void ProcessPayTick(ItemStackDisplay moneyStack, PlayerController player)
        {
            long remaining = purchaseCost - _netPaidAmount.Value;
            if (remaining <= 0) return;

            var inv = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (inv == null || inv.Money <= 0) return;

            if (moneyStack != null && moneyStack.StackCount > 0)
            {
                moneyStack.Remove(flyTarget: transform);
                SoundManager.Instance?.PlayEscalated("Pop2");
            }

            if (!inv.SpendMoney(1L)) return;

            if (IsServer) _netPaidAmount.Value = _netPaidAmount.Value + 1;

            if (_netPaidAmount.Value >= purchaseCost)
                CompletePurchase();
        }

        private ItemStackDisplay GetMoneyStack(PlayerController player)
        {
            if (player == null) return null;
            var backpack = player.GetComponent<BackpackDisplay>();
            return backpack != null ? backpack.MoneyStack : null;
        }

        private void CompletePurchase()
        {
            if (!IsServer) return;
            _netIsPurchased.Value = true;
            onPurchaseComplete.Invoke();   // 서버에서 실제 리워드 실행
            OnPurchased?.Invoke();

            CompleteAnimationClientRpc();
        }

        [ClientRpc]
        private void CompleteAnimationClientRpc()
        {
            PlayPurchaseEffect();

            transform.DOScale(Vector3.zero, disappearDuration)
                .SetEase(Ease.InBack)
                .OnComplete(() =>
                {
                    gameObject.SetActive(false);
                    OnDisappeared?.Invoke();
                });
        }

        private void PlayPurchaseEffect()
        {
            var prefab = Resources.Load<GameObject>("Prefabs/FX_WhiteArrow");
            if (prefab == null) return;

            var fx = Instantiate(prefab, transform.position, Quaternion.identity);
            var ps = fx.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                var main = ps.main;
                main.loop = false;
                ps.Play();
                Destroy(fx, main.duration + main.startLifetime.constantMax);
            }
            else
            {
                Destroy(fx, 5f);
            }
        }

        private void HandleEnter(Collider other)
        {
            if (!NetAuthority.IsServerOrOffline) return;
            if (_netIsPurchased.Value || purchaseCost <= 0) return;
            if (!other.CompareTag("Player")) return;
            _playerInside = other.GetComponentInParent<PlayerController>();
        }

        private void HandleExit(Collider other)
        {
            if (!NetAuthority.IsServerOrOffline) return;
            if (!other.CompareTag("Player")) return;
            var p = other.GetComponentInParent<PlayerController>();
            if (p != null && p == _playerInside)
            {
                _playerInside = null;
                _tickTimer    = 0f;
            }
        }
    }
}
