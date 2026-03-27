using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 아이템 수량을 표시하는 UI
/// Initialize/SetCount로 수량을 제어합니다.
/// </summary>
public class ItemCounter : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _countText;
    [SerializeField] private Image _progressBackground;
    [SerializeField] private Image _progressImage;

    private int _total;

    private void OnEnable()
    {
        // 활성화될 때 항상 진행도 초기화 (PurchaseZone.SetActive(true) 직후 fill이 잘못된 값으로 남는 것 방지)
        if (_progressImage != null)
            _progressImage.fillAmount = 0f;
    }

    public void Initialize(int total)
    {
        _total = total;
        if (_progressBackground != null)
            _progressBackground.color = new Color(1f, 1f, 1f, _progressBackground.color.a);

        if (_progressImage != null)
        {
            _progressImage.fillAmount = 0f;
            _progressImage.color = new Color(0f, 1f, 0f, _progressImage.color.a);
        }
        SetCount(total);
    }

    public void SetCount(int remaining)
    {
        if (_countText != null)
            _countText.text = remaining.ToString();

        if (_progressImage != null && _total > 0)
            _progressImage.fillAmount = 1f - (remaining / (float)_total);
    }

    /// <summary>텍스트를 변경하지 않고 progress bar만 업데이트합니다.</summary>
    public void SetProgress(float ratio)
    {
        if (_progressImage != null)
            _progressImage.fillAmount = Mathf.Clamp01(ratio);
    }
}
