using UnityEngine;
using UnityEngine.UI;

namespace PrisonMining.UI
{
    /// <summary>
    /// [View] 상단 HUD 레이어를 담당하며 ViewModel로부터 데이터를 전달받아 화면에 출력 (Legacy UI Text 대응)
    /// </summary>
    public class HUDView : MonoBehaviour
    {
        [Header("UI References (Legacy UI Text)")]
        public Text oreText;
        public Text moneyText;
        public Text handcuffText;
        public Text prisonerText;

        private GameViewModel _viewModel;

        private void Start()
        {
            _viewModel = GameViewModel.Instance;
            if (_viewModel != null)
            {
                // ViewModel의 이벤트 구독
                _viewModel.OnOreDisplayChanged += UpdateOreUI;
                _viewModel.OnMoneyDisplayChanged += UpdateMoneyUI;
                _viewModel.OnHandcuffDisplayChanged += UpdateHandcuffUI;
                _viewModel.OnPrisonerDisplayChanged += UpdatePrisonerUI;
                
                // 구독 직후 현재 상태 바로 반영
                _viewModel.TriggerInitialUpdate();
            }
        }

        private void UpdateOreUI(string value)
        {
            if (oreText != null) oreText.text = value;
        }

        private void UpdateMoneyUI(string value)
        {
            if (moneyText != null) moneyText.text = value;
        }

        private void UpdateHandcuffUI(string value)
        {
            if (handcuffText != null) handcuffText.text = value;
        }

        private void UpdatePrisonerUI(string value)
        {
            if (prisonerText != null) prisonerText.text = value;
        }

        private void OnDestroy()
        {
            if (_viewModel != null)
            {
                _viewModel.OnOreDisplayChanged -= UpdateOreUI;
                _viewModel.OnMoneyDisplayChanged -= UpdateMoneyUI;
                _viewModel.OnHandcuffDisplayChanged -= UpdateHandcuffUI;
                _viewModel.OnPrisonerDisplayChanged -= UpdatePrisonerUI;
            }
        }
    }
}
