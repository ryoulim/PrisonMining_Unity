using System;
using UnityEngine;

namespace PrisonMining.Core
{
    /// <summary>
    /// Unity Trigger 이벤트 3종을 C# 이벤트로 래핑합니다.
    /// 컴포넌트 간 직접 참조 없이 구독/해제로 Trigger 반응을 처리할 수 있습니다.
    /// </summary>
    public class TriggerProxy : MonoBehaviour
    {
        public event Action<Collider> OnEnter;
        public event Action<Collider> OnStay;
        public event Action<Collider> OnExit;

        private void OnTriggerEnter(Collider other)  => OnEnter?.Invoke(other);
        private void OnTriggerStay(Collider other)   => OnStay?.Invoke(other);
        private void OnTriggerExit(Collider other)   => OnExit?.Invoke(other);
    }
}
