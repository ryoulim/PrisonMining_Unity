using UnityEngine;
using System;
using PrisonMining.Player;
using PrisonMining.Core;

namespace PrisonMining.UI
{
    /// <summary>
    /// [ViewModel] 다수의 모델(Inventory, Prison)의 데이터를 묶어 UI에 공급
    /// </summary>
    public class GameViewModel : MonoBehaviour
    {
        /// <summary>GameManager.ViewModel 브리지를 통한 접근. 기존 호출부 변경 불필요.</summary>
        public static GameViewModel Instance => GameManager.ViewModel;

        private PlayerInventory _inventory;
        private PrisonManager _prison;

        // UI에 바인딩할 데이터 이벤트
        public event Action<string> OnOreDisplayChanged;
        public event Action<string> OnMoneyDisplayChanged;
        public event Action<string> OnHandcuffDisplayChanged;
        public event Action<string> OnPrisonerDisplayChanged;

        private void Awake()
        {
            // 두 가지 분리된 모델 참조
            _inventory = PlayerInventory.Instance;
            _prison = PrisonManager.Instance;
        }

        private void Start()
        {
            // 모델 참조가 아직 안 잡혔을 경우를 대비해 확실히 가져옴
            if (_inventory == null) _inventory = PlayerInventory.Instance;
            if (_prison == null) _prison = PrisonManager.Instance;

            // 각 모델의 데이터 변경 이벤트 구독 연결
            if (_inventory != null) _inventory.OnInventoryChanged += UpdateInventoryUI;
            if (_prison != null) _prison.OnPrisonDataChanged += UpdatePrisonUI;

            TriggerInitialUpdate();
        }

        public void TriggerInitialUpdate()
        {
            UpdateInventoryUI();
            UpdatePrisonUI();
        }

        private void UpdateInventoryUI()
        {
            if (_inventory == null) return;

            string oreStr = $"{_inventory.Ores}/{_inventory.maxOres}";
            OnOreDisplayChanged?.Invoke(oreStr);

            string moneyStr = _inventory.Money.ToString("N0");
            OnMoneyDisplayChanged?.Invoke(moneyStr);

            string handcuffStr = $"{_inventory.Handcuffs}/{_inventory.maxHandcuffs}";
            OnHandcuffDisplayChanged?.Invoke(handcuffStr);
        }

        private void UpdatePrisonUI()
        {
            if (_prison == null) return;

            string prisonerStr = _prison.CapturedPrisoners.ToString();
            OnPrisonerDisplayChanged?.Invoke(prisonerStr);
        }

        private void OnDestroy()
        {
            if (_inventory != null) _inventory.OnInventoryChanged -= UpdateInventoryUI;
            if (_prison != null) _prison.OnPrisonDataChanged -= UpdatePrisonUI;
        }
    }
}
