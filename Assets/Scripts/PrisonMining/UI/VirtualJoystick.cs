using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using PrisonMining.Core;

namespace PrisonMining.UI
{
    public class VirtualJoystick : MonoBehaviour, IDragHandler, IPointerUpHandler, IPointerDownHandler
    {
        public RectTransform visualBackground;
        public RectTransform handle;
        private Vector2 inputVector;
        private CanvasGroup canvasGroup;
        private RectTransform rootRect;

        /// <summary>GameManager.Joystick 브리지를 통한 접근. 기존 호출부 변경 불필요.</summary>
        public static VirtualJoystick Instance => GameManager.Joystick;

        public float Horizontal => inputVector.x;
        public float Vertical => inputVector.y;

        private void Awake()
        {
            rootRect = GetComponent<RectTransform>();
            
            // visualBackground가 설정안되어있다면 자동으로 첫번째 자식을 배경으로 삼음
            if (visualBackground == null) visualBackground = transform.GetChild(0).GetComponent<RectTransform>();
            if (handle == null) handle = visualBackground.GetChild(0).GetComponent<RectTransform>();

            canvasGroup = visualBackground.GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = visualBackground.gameObject.AddComponent<CanvasGroup>();

            // 처음에는 조이스틱 그래픽 숨김
            canvasGroup.alpha = 0f;

            // GraphicRaycaster가 터치를 감지하려면 Graphic 컴포넌트가 필요함.
            // 루트에 Image가 없으면 완전 투명한 Image를 추가하여 화면 가장자리 터치도 정상 수신.
            var img = GetComponent<UnityEngine.UI.Image>();
            if (img == null)
            {
                img = gameObject.AddComponent<UnityEngine.UI.Image>();
                img.color = new Color(0, 0, 0, 0); // 완전 투명
                img.raycastTarget = true; // 터치 감지는 유지
            }
        }

        public virtual void OnPointerDown(PointerEventData eventData)
        {
            // 터치 시작 시 실제 화면 터치 위치를 게임/에디터 해상도 스케일에 구애받지 않는 안전한 로컬 좌표로 변환
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, eventData.position, eventData.pressEventCamera, out Vector2 localPos))
            {
                // UI가 화면 모서리를 벗어나지 않도록 부모 Rect 공간 기준으로 위치 강제 제한(Clamping)
                float halfWidth = visualBackground.rect.width / 2f;
                float halfHeight = visualBackground.rect.height / 2f;

                float minX = rootRect.rect.xMin + halfWidth;
                float maxX = rootRect.rect.xMax - halfWidth;
                float minY = rootRect.rect.yMin + halfHeight;
                float maxY = rootRect.rect.yMax - halfHeight;

                localPos.x = Mathf.Clamp(localPos.x, minX, maxX);
                localPos.y = Mathf.Clamp(localPos.y, minY, maxY);

                visualBackground.anchoredPosition = localPos;
            }

            canvasGroup.alpha = 1f;
            OnDrag(eventData);
        }

        public virtual void OnDrag(PointerEventData eventData)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(visualBackground, eventData.position, eventData.pressEventCamera, out Vector2 pos))
            {
                pos.x = (pos.x / visualBackground.sizeDelta.x);
                pos.y = (pos.y / visualBackground.sizeDelta.y);

                inputVector = new Vector2(pos.x * 2, pos.y * 2);
                inputVector = (inputVector.magnitude > 1.0f) ? inputVector.normalized : inputVector;

                handle.anchoredPosition = new Vector2(
                    inputVector.x * (visualBackground.sizeDelta.x / 2),
                    inputVector.y * (visualBackground.sizeDelta.y / 2));
            }
        }

        public virtual void OnPointerUp(PointerEventData eventData)
        {
            inputVector = Vector2.zero;
            handle.anchoredPosition = Vector2.zero;
            // 손을 떼면 다시 숨김
            canvasGroup.alpha = 0f;
        }

        /// <summary>
        /// 조이스틱 입력을 잠금/해제합니다. 컷신 등 조작 차단이 필요할 때 사용합니다.
        /// </summary>
        public void SetLocked(bool locked)
        {
            enabled = !locked;
            if (locked)
            {
                inputVector = Vector2.zero;
                if (handle != null) handle.anchoredPosition = Vector2.zero;
                if (canvasGroup != null) canvasGroup.alpha = 0f;
            }
        }
    }
}
