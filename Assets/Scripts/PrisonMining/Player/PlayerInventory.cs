using UnityEngine;
using System;
using PrisonMining.Core;

namespace PrisonMining.Player
{
    /// <summary>
    /// [Model] 플레이어 소지품(인벤토리) 데이터 관리
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        /// <summary>GameManager.Inventory 브리지를 통한 접근. 기존 호출부 변경 불필요.</summary>
        public static PlayerInventory Instance => GameManager.Inventory;

        [Header("Capacity Limits")]
        public int maxOres = 50;
        public int maxHandcuffs = 10;
        public long maxMoney = 999999999;

        private int _currentOres;
        private int _currentHandcuffs;
        private long _currentMoney;

        // 데이터 변경 알림 (ViewModel 구독용)
        public event Action OnInventoryChanged;

        public int Ores => _currentOres;
        public int Handcuffs => _currentHandcuffs;
        public long Money => _currentMoney;

        /// <summary>도구 전환 시 호출. 최대치를 갱신하고 초과분은 자동으로 Clamp합니다.</summary>
        public void SetMaxOres(int newMax)
        {
            maxOres = newMax;
            int clamped = Mathf.Min(_currentOres, maxOres);
            if (clamped != _currentOres)
            {
                _currentOres = clamped;
                OnInventoryChanged?.Invoke();
            }
        }

        public bool AddOres(int amount)
        {
            if (_currentOres >= maxOres) return false;
            _currentOres = Mathf.Min(_currentOres + amount, maxOres);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool AddMoney(long amount)
        {
            if (_currentMoney >= maxMoney) return false;
            _currentMoney = (long)Mathf.Min(_currentMoney + amount, maxMoney);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool AddHandcuffs(int amount)
        {
            if (_currentHandcuffs >= maxHandcuffs) return false;
            _currentHandcuffs = Mathf.Min(_currentHandcuffs + amount, maxHandcuffs);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool UseHandcuffs(int amount)
        {
            if (_currentHandcuffs < amount) return false;
            _currentHandcuffs -= amount;
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool UseOres(int amount)
        {
            if (_currentOres < amount) return false;
            _currentOres -= amount;
            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool SpendMoney(long amount)
        {
            if (_currentMoney < amount) return false;
            _currentMoney -= amount;
            OnInventoryChanged?.Invoke();
            return true;
        }
    }
}
