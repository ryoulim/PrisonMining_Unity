using UnityEngine;
using UnityEngine.UI;
using PrisonMining.Core;

namespace PrisonMining.UI
{
    /// <summary>
    /// SoundButton 클릭 → VolumePanel 표시/숨김.
    /// VolumePanel 밖 클릭(Blocker) → 숨김.
    /// Slider 드래그 → AudioListener.volume 조절.
    /// </summary>
    public class SoundVolumeUI : MonoBehaviour
    {
        [Header("연결")]
        [Tooltip("SoundButton (클릭 시 패널 토글)")]
        public Button soundButton;

        [Tooltip("볼륨 슬라이더가 들어있는 패널 루트")]
        public GameObject volumePanel;

        [Tooltip("패널 외부 클릭을 감지하는 전체화면 투명 버튼")]
        public Button blocker;

        [Tooltip("볼륨 조절 Slider")]
        public Slider volumeSlider;

        private void Start()
        {
            if (soundButton != null)
                soundButton.onClick.AddListener(TogglePanel);

            if (blocker != null)
                blocker.onClick.AddListener(HidePanel);

            if (volumeSlider != null)
            {
                volumeSlider.minValue = 0f;
                volumeSlider.maxValue = 1f;
                volumeSlider.value    = AudioListener.volume;
                volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            }

            if (volumePanel != null)
                volumePanel.SetActive(false);
        }

        private void TogglePanel()
        {
            if (volumePanel == null) return;
            volumePanel.SetActive(!volumePanel.activeSelf);
        }

        private void HidePanel()
        {
            if (volumePanel != null)
                volumePanel.SetActive(false);
        }

        private void OnVolumeChanged(float value)
        {
            AudioListener.volume = value;
        }
    }
}
