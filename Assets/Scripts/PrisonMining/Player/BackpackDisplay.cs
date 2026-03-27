using UnityEngine;
using PrisonMining.MapObjects;

namespace PrisonMining.Player
{
    /// <summary>
    /// [View] 플레이어 등 뒤/앞에 인벤토리 아이템(광물, 돈, 수갑)을 Y축으로 쌓아서 시각적으로 표시하는 컴포넌트.
    /// PlayerInventory.OnInventoryChanged 이벤트를 구독하여 인벤토리 변경 시 자동 갱신.
    ///
    /// 정렬 순서:
    ///   -Z*1 : 광석 (등에 가장 가까운 쪽)
    ///   -Z*2 : 돈    (광석이 0개이면 -Z*1로 이동)
    ///   +Z*1 : 수갑  (플레이어 앞쪽)
    /// </summary>
    public class BackpackDisplay : MonoBehaviour
    {
        // ──────────────────────────────────────────────────────────────────────
        // 인스펙터 필드
        // ──────────────────────────────────────────────────────────────────────

        [Header("Stack Displays")]
        [Tooltip("광석 스택 ItemStackDisplay 컴포넌트")]
        [SerializeField] private ItemStackDisplay _oreStackDisplay;
        [Tooltip("돈 스택 ItemStackDisplay 컴포넌트")]
        [SerializeField] private ItemStackDisplay _moneyStackDisplay;
        [Tooltip("수갑 스택 ItemStackDisplay 컴포넌트")]
        [SerializeField] private ItemStackDisplay _handcuffStackDisplay;

        public ItemStackDisplay OreStack      => _oreStackDisplay;
        public ItemStackDisplay HandcuffStack => _handcuffStackDisplay;
        public ItemStackDisplay MoneyStack    => _moneyStackDisplay;

        [Header("Stack Settings")]
        [Tooltip("종류별 Z 오프셋 간격. 광석은 -Z*1, 돈은 -Z*2, 수갑은 +Z*1 적용.")]
        public float zOffset = 1f;


        // ──────────────────────────────────────────────────────────────────────
        // 런타임 상태
        // ──────────────────────────────────────────────────────────────────────

        private PlayerInventory _inventory;

        // 씬에서 설정한 각 스택의 원래 로컬 위치 (오프셋 기준점)
        private Vector3 _oreBaseLocalPos;
        private Vector3 _moneyBaseLocalPos;
        private Vector3 _handcuffBaseLocalPos;

        // ──────────────────────────────────────────────────────────────────────
        // Unity 생명주기
        // ──────────────────────────────────────────────────────────────────────

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            if (_inventory == null) _inventory = GetComponentInParent<PlayerInventory>();
            if (_inventory == null && PlayerInventory.Instance != null) _inventory = PlayerInventory.Instance;
            if (_inventory == null)
                Debug.LogWarning("[BackpackDisplay] PlayerInventory를 찾을 수 없습니다.");

            // 씬 배치 기준 위치 캐시 — RefreshDisplay보다 먼저 기록해야 초기화 전 값을 보존
            if (_oreStackDisplay      != null) _oreBaseLocalPos      = _oreStackDisplay.transform.localPosition;
            if (_moneyStackDisplay    != null) _moneyBaseLocalPos    = _moneyStackDisplay.transform.localPosition;
            if (_handcuffStackDisplay != null) _handcuffBaseLocalPos = _handcuffStackDisplay.transform.localPosition;
        }

        private void OnEnable()
        {
            if (_inventory != null)
                _inventory.OnInventoryChanged += RefreshDisplay;
        }

        private void OnDisable()
        {
            if (_inventory != null)
                _inventory.OnInventoryChanged -= RefreshDisplay;
        }

        private void Start()
        {
            RefreshDisplay();
        }

        // ──────────────────────────────────────────────────────────────────────
        // 핵심 로직
        // ──────────────────────────────────────────────────────────────────────

        public void RefreshDisplay()
        {
            if (_inventory == null) return;

            int targetOres      = _inventory.Ores;
            int targetMoney = (int)Mathf.Max(0L, _inventory.Money);
            int targetHandcuffs = _inventory.Handcuffs;

            // zOffset은 광석과 돈을 동시에 표시할 때만 두 스택의 간격으로 사용
            bool bothOreAndMoney = targetOres > 0 && targetMoney > 0;
            SetLocalZ(_oreStackDisplay,      0f,                          _oreBaseLocalPos);
            SetLocalZ(_moneyStackDisplay,    bothOreAndMoney ? zOffset : 0f, _moneyBaseLocalPos);
            SetLocalZ(_handcuffStackDisplay, 0f,                          _handcuffBaseLocalPos);

            SyncStack(_oreStackDisplay, targetOres);
            SyncStack(_moneyStackDisplay, targetMoney);
            SyncStack(_handcuffStackDisplay, targetHandcuffs);
        }

        private void SetLocalZ(ItemStackDisplay stack, float zOffset, Vector3 baseLocalPos)
        {
            if (stack == null) return;
            var t      = stack.transform;
            var target = baseLocalPos + new Vector3(0f, 0f, zOffset);
            if (!Mathf.Approximately(t.localPosition.z, target.z))
                t.localPosition = target;
        }

        // 스택 카운트를 target에 맞게 Add/Remove로 동기화 (풀 실패 시 무한 루프 방지용 for 사용)
        private void SyncStack(ItemStackDisplay stack, int target)
        {
            if (stack == null) return;
            int delta = target - stack.StackCount;
            if (delta > 0) for (int i = 0; i < delta; i++) stack.Add();
            else           for (int i = 0; i < -delta; i++) stack.Remove();
        }

#if UNITY_EDITOR
        private void OnValidate() => RefreshDisplay();
#endif
    }
}
