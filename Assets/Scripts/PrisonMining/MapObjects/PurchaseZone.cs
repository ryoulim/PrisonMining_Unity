using System;
using UnityEngine;
using UnityEngine.Events;
using PrisonMining.Player;
using PrisonMining.Core;
using PrisonMining.Network;
using DG.Tweening;

namespace PrisonMining.MapObjects
{
    /// <summary>
    /// SolidCanvasZone과 함께 사용하는 구매 처리 컴포넌트.
    /// 플레이어가 Zone 안에 머무르는 동안 틱마다 돈 메쉬 1개를 MoneyStack에서 꺼내 Zone으로 날립니다.
    /// 틱 간격은 PlayerMoneyStack의 speedScaleCoeff에 의해 자동 가속됩니다.
    ///
    /// 리워드 연결 방법:
    ///   1. 같은 오브젝트에 ToolUpgradeZoneReward / AutoMinerZoneReward 컴포넌트 추가
    ///   2. onPurchaseComplete 이벤트에 해당 컴포넌트의 Execute() 메서드를 드래그 연결
    /// </summary>
    [RequireComponent(typeof(SolidCanvasZone))]
    public class PurchaseZone : MonoBehaviour
    {
        [Header("구매 조건")]
        [Tooltip("구매 비용. 0이면 무료 진입.")]
        public long purchaseCost = 0;

        [Header("이벤트")]
        [Tooltip("구매 완료 시 실행할 콜백. 리워드 컴포넌트의 Execute()를 드래그로 연결하세요.")]
        public UnityEvent onPurchaseComplete;

        [Header("사라짐 애니메이션")]
        [Tooltip("스케일 축소 후 비활성화까지 걸리는 시간(초).")]
        public float disappearDuration = 0.4f;

        [Header("지불 연출")]
        [Tooltip("기본 틱 간격 (초). PlayerMoneyStack의 speedScaleCoeff에 의해 자동 가속됩니다.\n" +
                 "실제 간격 = baseTickInterval / (1 + MoneyStack개수 × speedScaleCoeff)")]
        [SerializeField] private float _baseTickInterval = 0.125f;

        /// <summary>구매 완료 여부.</summary>
        public bool IsPurchased { get; private set; }

        /// <summary>구매 완료 시 발행되는 C# 이벤트. (즉시 발행)</summary>
        public event Action OnPurchased;

        /// <summary>사라짐 애니메이션 완료 후 발행되는 C# 이벤트. ZoneProgressionManager 등에서 구독합니다.</summary>
        public event Action OnDisappeared;

        private TriggerProxy    _trigger;
        private ItemCounter     _itemCounter;
        private BackpackDisplay _backpackCache;
        private long  _paidAmount;
        private float _tickTimer;
        private bool  _playerInside;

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

            _paidAmount   = 0;
            _tickTimer    = 0f;
            _playerInside = false;
            if (_itemCounter != null)
            {
                _itemCounter.gameObject.SetActive(true);
                _itemCounter.SetProgress(0f);
            }
        }

        private void OnDisable()
        {
            _playerInside = false;
        }

        private void OnDestroy()
        {
            if (_trigger != null)
            {
                _trigger.OnEnter -= HandleEnter;
                _trigger.OnExit  -= HandleExit;
            }
        }

        private void Update()
        {
            // [NGO] 구매 로직은 호스트(또는 싱글)에서만. 클라이언트는 트리거만 로컬로 반응.
            if (!NetAuthority.IsServerOrOffline) return;
            if (!_playerInside || IsPurchased || purchaseCost <= 0) return;

            var moneyStack   = GetMoneyStack();
            float tickInterval = moneyStack != null
                ? moneyStack.GetScaledDuration(_baseTickInterval)
                : _baseTickInterval;

            _tickTimer += Time.deltaTime;
            while (_tickTimer >= tickInterval && !IsPurchased)
            {
                _tickTimer -= tickInterval;
                ProcessPayTick(moneyStack);
            }
        }

        private void ProcessPayTick(ItemStackDisplay moneyStack)
        {
            long remaining = purchaseCost - _paidAmount;
            if (remaining <= 0) return;

            var inv = PlayerInventory.Instance;
            if (inv == null || inv.Money <= 0) return;

            // 비주얼 먼저: MoneyStack에서 1개 꺼내 Zone으로 비행
            // → inv.SpendMoney(1) 이후 SyncStack의 delta=0이 되어 중복 Remove 방지
            if (moneyStack != null && moneyStack.StackCount > 0)
            {
                moneyStack.Remove(flyTarget: transform);
                SoundManager.Instance?.PlayEscalated("Pop2");
            }

            if (!inv.SpendMoney(1L)) return;

            _paidAmount += 1;

            // 진행도 업데이트 (텍스트는 그대로 유지)
            _itemCounter?.SetProgress(_paidAmount / (float)purchaseCost);

            if (_paidAmount >= purchaseCost)
                CompletePurchase();
        }

        private ItemStackDisplay GetMoneyStack()
        {
            if (_backpackCache == null)
            {
                var player = PlayerController.Instance;
                if (player == null) return null;
                _backpackCache = player.GetComponent<BackpackDisplay>();
            }
            return _backpackCache != null ? _backpackCache.MoneyStack : null;
        }

        private void CompletePurchase()
        {
            IsPurchased = true;
            onPurchaseComplete.Invoke();
            OnPurchased?.Invoke();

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
            if (IsPurchased || purchaseCost <= 0) return;
            if (!other.CompareTag("Player")) return;
            _playerInside = true;
        }

        private void HandleExit(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            _playerInside = false;
            _tickTimer    = 0f;
        }
    }
}
