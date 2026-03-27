using TMPro;
using UnityEngine;
using DG.Tweening;

namespace PrisonMining.MapObjects
{
    /// <summary>
    /// 돈 아이콘이 시작 위치에서 목표 위치로 날아가다 사라지는 연출.
    /// PurchaseZone이 Instantiate하여 사용합니다.
    /// </summary>
    public class MoneyFlyEffect : MonoBehaviour
    {
        private TextMeshPro _tmp;

        private void Awake()
        {
            _tmp = gameObject.AddComponent<TextMeshPro>();
            _tmp.text = "₩";
            _tmp.fontSize = 2.5f;
            _tmp.color = Color.yellow;
            _tmp.alignment = TextAlignmentOptions.Center;
            _tmp.sortingOrder = 10;
        }

        public void Play(Vector3 startWorldPos, Vector3 targetWorldPos, float flyDuration)
        {
            transform.position = startWorldPos;
            transform.localScale = Vector3.one;

            Sequence seq = DOTween.Sequence();
            seq.Append(transform.DOMove(targetWorldPos, flyDuration).SetEase(Ease.InCubic));
            seq.Join(
                DOTween.To(
                    () => _tmp.color,
                    c => _tmp.color = c,
                    new Color(1f, 1f, 0f, 0f),
                    flyDuration * 0.6f
                ).SetDelay(flyDuration * 0.4f)
            );
            seq.OnComplete(() => Destroy(gameObject));
        }
    }
}
