using UnityEngine;
using TMPro;
using DG.Tweening;

namespace PrisonMining.UI
{
    /// <summary>
    /// 인벤토리 가득참 시 플레이어 머리 위에 "MAX" 텍스트를 띄웁니다.
    /// 쿨다운으로 스팸 방지. 씬에서 _text 참조를 연결하세요.
    /// </summary>
    public class FloatingMaxText : MonoBehaviour
    {
        [SerializeField] private TextMeshPro _text;
        [SerializeField] private float _floatHeight = 1.2f;
        [SerializeField] private float _duration = 1.0f;
        [SerializeField] private float _cooldown = 1.5f;

        private Vector3 _startLocalPos;
        private float _lastShowTime = -999f;
        private Tween _tween;

        private void Awake()
        {
            if (_text == null) return;
            _startLocalPos = _text.transform.localPosition;
            _text.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_text == null || !_text.gameObject.activeSelf) return;
            var cam = Camera.main;
            if (cam != null)
                _text.transform.rotation = cam.transform.rotation;
        }

        public void Show()
        {
            if (_text == null) return;
            if (Time.time - _lastShowTime < _cooldown) return;
            _lastShowTime = Time.time;

            _tween?.Kill();
            _text.transform.localPosition = _startLocalPos;
            _text.color = new Color(_text.color.r, _text.color.g, _text.color.b, 1f);
            _text.gameObject.SetActive(true);

            _tween = DOTween.Sequence()
                .Join(_text.transform.DOLocalMoveY(_startLocalPos.y + _floatHeight, _duration).SetEase(Ease.OutCubic))
                .Join(DOTween.To(
                    () => _text.color.a,
                    a => _text.color = new Color(_text.color.r, _text.color.g, _text.color.b, a),
                    0f, _duration).SetEase(Ease.InQuad))
                .OnComplete(() => _text.gameObject.SetActive(false));
        }
    }
}
