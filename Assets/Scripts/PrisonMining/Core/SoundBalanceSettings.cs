using System.Collections.Generic;
using UnityEngine;

namespace PrisonMining.Core
{
    /// <summary>
    /// 클립별 볼륨 배율 설정.
    /// ScriptableObject 에셋으로 저장되므로 Play Mode 중 Inspector에서
    /// 수정한 값이 게임 중단 후에도 그대로 유지됩니다.
    ///
    /// 생성: Assets 우클릭 → Create → PrisonMining → Sound Balance Settings
    /// </summary>
    [CreateAssetMenu(
        fileName = "SoundBalanceSettings",
        menuName  = "PrisonMining/Sound Balance Settings")]
    public class SoundBalanceSettings : ScriptableObject
    {
        [System.Serializable]
        public class Entry
        {
            public string clipName;
            [Range(0f, 2f)]
            [Tooltip("1 = 원본 볼륨 / 0.5 = 절반 / 2 = 2배")]
            public float volumeMultiplier = 1f;
        }

        [Tooltip("Play Mode 중 수정해도 중단 후 저장됩니다.")]
        public List<Entry> entries = new();

        public float GetMultiplier(string clipName)
        {
            foreach (var e in entries)
                if (e.clipName == clipName) return e.volumeMultiplier;
            return 1f;
        }
    }
}
