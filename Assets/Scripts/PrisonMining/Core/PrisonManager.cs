using UnityEngine;
using System;

namespace PrisonMining.Core
{
    /// <summary>
    /// 감옥 내 수감된 죄수 수를 관리합니다.
    /// 점수 표시 및 게임 종료 판정은 Jail 클래스가 담당합니다.
    /// </summary>
    public class PrisonManager : MonoBehaviour
    {
        /// <summary>GameManager.Prison 브리지를 통한 접근. 기존 호출부 변경 불필요.</summary>
        public static PrisonManager Instance => GameManager.Prison;

        private int _totalCapturedPrisoners;

        public event Action OnPrisonDataChanged;

        public int CapturedPrisoners => _totalCapturedPrisoners;

        /// <summary>
        /// 죄수를 InJail 상태로 전환하고 카운트를 증가시킵니다.
        /// 죄수는 이미 Jail.GetNextSlotPosition()이 제공한 위치에 도달한 상태입니다.
        /// </summary>
        public void AssignJailSlot(Prisoner prisoner)
        {
            if (prisoner == null) return;
            prisoner.currentState = Prisoner.State.InJail;
            IncrementCapturedPrisoners();
        }

        public void IncrementCapturedPrisoners()
        {
            _totalCapturedPrisoners++;
            OnPrisonDataChanged?.Invoke();
        }

        public bool UseReleasedPrisoners(int amount)
        {
            if (_totalCapturedPrisoners < amount) return false;
            _totalCapturedPrisoners -= amount;
            OnPrisonDataChanged?.Invoke();
            return true;
        }
    }
}
