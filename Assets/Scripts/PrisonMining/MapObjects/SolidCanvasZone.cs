using UnityEngine;
using UnityEngine.UI;
using PrisonMining.Core;

namespace PrisonMining.MapObjects
{
    /// <summary>
    /// 단색(Solid) 테두리를 그리며, 내부에 바닥과 평행한 World Space Canvas를 자동 생성합니다.
    /// 구매 로직은 PurchaseZone 컴포넌트를 별도로 추가하세요.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(BoxCollider))]
    [RequireComponent(typeof(LineRenderer))]
    public class SolidCanvasZone : TriggerProxy
    {
        [Header("Zone Visual Settings")]
        public Color borderColor = Color.white;
        public float lineWidth = 0.15f;

        private BoxCollider _boxCollider;
        private LineRenderer _lineRenderer;

        [HideInInspector]
        public Canvas innerCanvas;

        private void Awake()
        {
            InitializeZone();
        }

        private void OnEnable()
        {
            InitializeZone();
        }

        public void InitializeZone()
        {
            if (_boxCollider == null) _boxCollider = GetComponent<BoxCollider>();
            _boxCollider.isTrigger = true;

            if (_lineRenderer == null) _lineRenderer = GetComponent<LineRenderer>();

            _lineRenderer.useWorldSpace = true;
            _lineRenderer.loop = true;
            _lineRenderer.textureMode = LineTextureMode.Stretch;

            Material solidMat = new Material(Shader.Find("Sprites/Default"));
            _lineRenderer.material = solidMat;

            UpdateLinePoints();
            SetupCanvas();
        }

        private void SetupCanvas()
        {
            if (innerCanvas == null)
            {
                innerCanvas = GetComponentInChildren<Canvas>();
                if (innerCanvas == null)
                {
                    GameObject canvasObj = new GameObject("ZoneCanvas");
                    canvasObj.transform.SetParent(transform, false);

                    innerCanvas = canvasObj.AddComponent<Canvas>();
                    innerCanvas.renderMode = RenderMode.WorldSpace;

                    canvasObj.AddComponent<GraphicRaycaster>();
                }
            }

            RectTransform rt = innerCanvas.GetComponent<RectTransform>();

            if (_boxCollider != null)
            {
                float yOffset = 0.05f;

                Vector3 pScale = transform.localScale;
                // scale 0 방지: 0이면 나눗셈 Infinity가 되어 크래시 유발
                if (pScale.x == 0f || pScale.y == 0f || pScale.z == 0f) return;
                rt.localScale = new Vector3(1f / pScale.x, 1f / pScale.z, 1f / pScale.y);
                rt.localRotation = Quaternion.Euler(90f, 0f, 0f);

                rt.sizeDelta = new Vector2(_boxCollider.size.x * pScale.x, _boxCollider.size.z * pScale.z);

                Vector3 worldCenter = transform.TransformPoint(_boxCollider.center);
                rt.position = worldCenter + Vector3.up * yOffset;
            }
        }

        private void Update()
        {
            if (transform.hasChanged)
            {
                UpdateLinePoints();
                SetupCanvas();
                transform.hasChanged = false;
            }
        }

        private void UpdateLinePoints()
        {
            if (_boxCollider == null || _lineRenderer == null) return;

            Vector3 center = _boxCollider.center;
            Vector3 size = _boxCollider.size;

            Vector3 p0 = transform.TransformPoint(center + new Vector3(-size.x, 0, -size.z) * 0.5f);
            Vector3 p1 = transform.TransformPoint(center + new Vector3(-size.x, 0,  size.z) * 0.5f);
            Vector3 p2 = transform.TransformPoint(center + new Vector3( size.x, 0,  size.z) * 0.5f);
            Vector3 p3 = transform.TransformPoint(center + new Vector3( size.x, 0, -size.z) * 0.5f);

            Vector3 offset = Vector3.up * 0.05f;

            _lineRenderer.positionCount = 4;
            _lineRenderer.SetPositions(new Vector3[] { p0 + offset, p1 + offset, p2 + offset, p3 + offset });

            if (_lineRenderer.sharedMaterial != null)
                _lineRenderer.sharedMaterial.color = borderColor;

            _lineRenderer.startColor = borderColor;
            _lineRenderer.endColor = borderColor;
            _lineRenderer.startWidth = lineWidth;
            _lineRenderer.endWidth = lineWidth;
        }
    }
}
