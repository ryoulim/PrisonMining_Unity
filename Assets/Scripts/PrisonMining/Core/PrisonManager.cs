using UnityEngine;
using Unity.Netcode;
using System;

namespace PrisonMining.Core
{
    /// <summary>
    /// 감옥 내 수감된 죄수 수를 관리합니다 (네트워크 공유 상태).
    ///
    /// [학습 포인트 — In-Scene NetworkBehaviour + NetworkVariable]
    /// 이 매니저는 씬에 하나 배치. NetworkObject가 붙어 있어야 합니다.
    /// 모든 클라이언트가 동일한 CapturedPrisoners 값을 보도록 NetworkVariable 사용.
    ///
    /// 쓰기는 서버만 가능. Prisoner가 감옥에 도착했다는 판단도 서버에서 일어나므로
    /// 자연스러운 흐름이 됩니다 (Prisoner AI도 서버에서만 돔).
    /// </summary>
    public class PrisonManager : NetworkBehaviour
    {
        /// <summary>GameManager.Prison 브리지를 통한 접근. 기존 호출부 변경 불필요.</summary>
        public static PrisonManager Instance => GameManager.Prison;

        // 서버가 쓰고 모두가 읽는 카운터
        private readonly NetworkVariable<int> _capturedPrisoners =
            new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>값이 바뀔 때 로컬 리스너를 깨우기 위한 이벤트. (Jail ScoreText 등이 구독)</summary>
        public event Action OnPrisonDataChanged;

        public int CapturedPrisoners => _capturedPrisoners.Value;

        // ─────────────────────────────────────────

        public override void OnNetworkSpawn()
        {
            // NetworkVariable 변경은 모두에게 브로드캐스트되므로 각 클라이언트가 자신의 이벤트를 쏘게 됨
            _capturedPrisoners.OnValueChanged += HandleCapturedChanged;
        }

        public override void OnNetworkDespawn()
        {
            _capturedPrisoners.OnValueChanged -= HandleCapturedChanged;
        }

        private void HandleCapturedChanged(int _, int __) => OnPrisonDataChanged?.Invoke();

        // ─────────────────────────────────────────
        // 서버 권위 API — 호출부(Prisoner 등)는 서버 컨텍스트에서만 부릅니다.
        // ─────────────────────────────────────────

        /// <summary>
        /// 죄수를 InJail 상태로 전환하고 카운트를 증가시킵니다.
        /// Prisoner AI가 서버에서 마지막 웨이포인트 도착 시 호출.
        /// </summary>
        public void AssignJailSlot(Prisoner prisoner)
        {
            if (!IsServer) return;
            if (prisoner == null) return;
            prisoner.currentState = Prisoner.State.InJail;
            IncrementCapturedPrisoners();
        }

        public void IncrementCapturedPrisoners()
        {
            if (!IsServer) return;
            _capturedPrisoners.Value++;
        }

        public bool UseReleasedPrisoners(int amount)
        {
            if (!IsServer) return false;
            if (_capturedPrisoners.Value < amount) return false;
            _capturedPrisoners.Value -= amount;
            return true;
        }
    }
}
