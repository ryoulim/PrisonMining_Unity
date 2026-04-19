using UnityEngine;
using Unity.Netcode;
using System;
using PrisonMining.Core;

namespace PrisonMining.Player
{
    /// <summary>
    /// [Model] 플레이어 소지품(인벤토리) 데이터 관리 — 네트워크화.
    ///
    /// [학습 포인트 — NetworkVariable 패턴]
    /// ─ NetworkVariable<T> 은 "서버가 쓰면 모든 클라에 자동 복제되는 값".
    ///   여기선 인벤토리 상태(광석/수갑/돈)가 서버 권위로 유지되고,
    ///   Owner 클라이언트(자기 자신)의 UI는 이 값을 구독해서 갱신합니다.
    ///
    /// ─ 쓰기 권한 기본값: 서버만 가능.
    ///   플레이어가 "광석 주워"라고 하면 ServerRpc로 요청 → 서버에서 NetworkVariable 갱신
    ///   → 자동으로 Owner에게 복제 → UI가 OnValueChanged 이벤트로 반응.
    ///
    /// ─ OnValueChanged : 값이 복제돼 바뀌면 호출. UI 갱신은 여기서.
    ///   (기존 OnInventoryChanged 이벤트를 NetworkVariable 콜백으로 이전)
    /// </summary>
    public class PlayerInventory : NetworkBehaviour
    {
        /// <summary>
        /// [호환용] 로컬 오너의 인벤토리 반환.
        /// 내부적으로 GameManager.Inventory 와 동일. 기존 코드 경로 유지를 위해 남겨둡니다.
        /// </summary>
        public static PlayerInventory Instance => GameManager.Inventory;

        [Header("Capacity Limits")]
        public int  maxOres      = 50;
        public int  maxHandcuffs = 10;
        public long maxMoney     = 999999999;

        // ─────────────────────────────────────────
        // 네트워크 복제 상태 — 서버만 쓰기, 모두 읽기
        // ─────────────────────────────────────────
        private readonly NetworkVariable<int>  _ores      = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int>  _handcuffs = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<long> _money     = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        // 기존 코드 호환용 접근자
        public int  Ores      => _ores.Value;
        public int  Handcuffs => _handcuffs.Value;
        public long Money     => _money.Value;

        /// <summary>UI(BackpackDisplay 등)가 구독하는 값 변경 알림.</summary>
        public event Action OnInventoryChanged;

        // ─────────────────────────────────────────
        // 네트워크 라이프사이클
        // ─────────────────────────────────────────

        public override void OnNetworkSpawn()
        {
            _ores.OnValueChanged      += (_, __) => OnInventoryChanged?.Invoke();
            _handcuffs.OnValueChanged += (_, __) => OnInventoryChanged?.Invoke();
            _money.OnValueChanged     += (_, __) => OnInventoryChanged?.Invoke();
        }

        // ─────────────────────────────────────────
        // 공개 API
        //
        // 호출자(플레이어 로컬) 관점에선 기존과 거의 동일하게 AddOres(1)이라고 쓰지만,
        // 내부적으로는 ServerRpc를 거쳐 서버에서만 실제 값 변경이 일어납니다.
        // ─────────────────────────────────────────

        /// <summary>도구 전환 시 호출. 최대치를 갱신하고 초과분은 자동으로 Clamp합니다.</summary>
        public void SetMaxOres(int newMax)
        {
            if (!IsOwner) return;                 // 자기 인벤토리만 건드리게 가드
            SetMaxOresServerRpc(newMax);
        }

        public bool AddOres(int amount)
        {
            if (!IsOwner) return false;
            if (_ores.Value >= maxOres) return false;
            AddOresServerRpc(amount);
            return true;
        }

        public bool AddMoney(long amount)
        {
            if (!IsOwner) return false;
            if (_money.Value >= maxMoney) return false;
            AddMoneyServerRpc(amount);
            return true;
        }

        public bool AddHandcuffs(int amount)
        {
            if (!IsOwner) return false;
            if (_handcuffs.Value >= maxHandcuffs) return false;
            AddHandcuffsServerRpc(amount);
            return true;
        }

        public bool UseHandcuffs(int amount)
        {
            if (!IsOwner) return false;
            if (_handcuffs.Value < amount) return false;
            UseHandcuffsServerRpc(amount);
            return true;
        }

        public bool UseOres(int amount)
        {
            if (!IsOwner) return false;
            if (_ores.Value < amount) return false;
            UseOresServerRpc(amount);
            return true;
        }

        public bool SpendMoney(long amount)
        {
            if (!IsOwner) return false;
            if (_money.Value < amount) return false;
            SpendMoneyServerRpc(amount);
            return true;
        }

        // ─────────────────────────────────────────
        // ServerRpc — 서버에서만 실제 값 변경
        //
        // [학습 포인트]
        // RequireOwnership = true (기본값): 이 ServerRpc는 Owner만 호출 가능.
        // 치팅 방지용. 다른 플레이어의 인벤토리를 조작할 수 없게 강제.
        // ─────────────────────────────────────────

        [ServerRpc] private void SetMaxOresServerRpc(int newMax)
        {
            maxOres = newMax;
            int clamped = Mathf.Min(_ores.Value, maxOres);
            if (clamped != _ores.Value) _ores.Value = clamped;
        }

        [ServerRpc] private void AddOresServerRpc(int amount)
        {
            _ores.Value = Mathf.Min(_ores.Value + amount, maxOres);
        }

        [ServerRpc] private void AddMoneyServerRpc(long amount)
        {
            _money.Value = (long)Mathf.Min(_money.Value + amount, maxMoney);
        }

        [ServerRpc] private void AddHandcuffsServerRpc(int amount)
        {
            _handcuffs.Value = Mathf.Min(_handcuffs.Value + amount, maxHandcuffs);
        }

        [ServerRpc] private void UseHandcuffsServerRpc(int amount)
        {
            if (_handcuffs.Value >= amount) _handcuffs.Value -= amount;
        }

        [ServerRpc] private void UseOresServerRpc(int amount)
        {
            if (_ores.Value >= amount) _ores.Value -= amount;
        }

        [ServerRpc] private void SpendMoneyServerRpc(long amount)
        {
            if (_money.Value >= amount) _money.Value -= amount;
        }
    }
}
