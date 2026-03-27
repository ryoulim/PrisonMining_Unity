using UnityEngine;
using PrisonMining.Core;
using Unity.VisualScripting;

namespace PrisonMining.MapObjects
{
    /// <summary>
    /// 에디터와 런타임 모두에서 작동하며, 지정된 크기만큼 바닥에 점선 박스를 그려줍니다.
    /// 플레이어 진입 시 점선의 색상을 변경하는 기능이 포함되어 있습니다.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(BoxCollider))]
    [RequireComponent(typeof(LineRenderer))]
    public class InteractableZone : TriggerProxy
    {
        [Header("Zone Visual Settings")]
        public Color normalColor = new Color(1f, 1f, 1f, 0.8f); // 기본 점선 색상 (하얀색)
        public Color activeColor = new Color(0f, 1f, 0f, 0.8f); // 진입 시 색상 (초록색)
        public float lineWidth = 0.15f; // 선 두께
        public float dashLength = 0.5f; // 점선 한 칸의 길이

        private BoxCollider _boxCollider;
        private LineRenderer _lineRenderer;
        private Material _dashedMaterial;

        // 유니티 생명주기
        private void Awake()        {
            InitializeZone();
            OnEnter += ChangeLineColorActive;
            OnExit  += ChangeLineColorNormal;
        }

        private void Enable()
        {
            InitializeZone();
        }

        private void Update()
        {
            // 트랜스폼(위치,회전,스케일)이 변할 때마다 LineRenderer 점을 즉각 갱신
            if (transform.hasChanged)
            {
                UpdateLinePoints();
                transform.hasChanged = false;
            }
        }

        // 초기화 함수
        private void InitializeZone()
        {
            if (_boxCollider == null)
                _boxCollider = GetComponent<BoxCollider>();
            _boxCollider.isTrigger = true; // 무조건 Trigger 모드

            if (_lineRenderer == null)
                _lineRenderer = GetComponent<LineRenderer>();

            _lineRenderer.useWorldSpace = true;
            _lineRenderer.loop = true;
            _lineRenderer.startWidth = lineWidth;
            _lineRenderer.endWidth = lineWidth;
            
            // 타일 모드를 사용하여 텍스처가 구간마다 반복되게 함
            _lineRenderer.textureMode = LineTextureMode.Tile;

            // 절차적으로 점선(Dashed) 텍스처 메모리상에 생성
            if (_dashedMaterial == null)
            {
                Texture2D tex = new Texture2D(128, 4, TextureFormat.RGBA32, false);
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Repeat;
                
                Color clear = new Color(1f, 1f, 1f, 0f);
                for (int x = 0; x < 128; x++)
                {
                    // 절반은 하얀색, 절반은 투명하게 칠해 점선 효과 구현
                    Color c = x < 64 ? Color.white : clear;
                    for (int y = 0; y < 4; y++) tex.SetPixel(x, y, c);
                }
                tex.Apply();

                // UI 기본 셰이더 혹은 투명 셰이더 적용
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("UI/Default");
                
                _dashedMaterial = new Material(shader);
                _dashedMaterial.mainTexture = tex;
            }

            _dashedMaterial.color = normalColor;
            _lineRenderer.material = _dashedMaterial;

            UpdateLinePoints();
        }
        
        private void UpdateLinePoints()
        {
            if (_boxCollider == null || _lineRenderer == null)
                return;

            Vector3 center = _boxCollider.center;
            Vector3 size = _boxCollider.size;

            // BoxCollider의 범위 크기를 기반으로 4개 꼭짓점의 로컬 -> 월드 좌표 계산
            Vector3 p0 = transform.TransformPoint(center + new Vector3(-size.x, 0, -size.z) * 0.5f);
            Vector3 p1 = transform.TransformPoint(center + new Vector3(-size.x, 0,  size.z) * 0.5f);
            Vector3 p2 = transform.TransformPoint(center + new Vector3( size.x, 0,  size.z) * 0.5f);
            Vector3 p3 = transform.TransformPoint(center + new Vector3( size.x, 0, -size.z) * 0.5f);

            // 다른 지형(바닥)과 겹쳐 번들거리는 현상(Z-Fighting)을 방지하기 위해 미세하게 위로 띄움
            Vector3 offset = Vector3.up * 0.05f;

            _lineRenderer.positionCount = 4;
            _lineRenderer.SetPositions(new Vector3[] { p0 + offset, p1 + offset, p2 + offset, p3 + offset });

            if (_dashedMaterial != null)
            {
                // 타일링 크기를 맞추어 점선의 밀도를 조절
                _dashedMaterial.mainTextureScale = new Vector2(1f / dashLength, 1f);
                
                _lineRenderer.startWidth = lineWidth;
                _lineRenderer.endWidth = lineWidth;
            }
        }

        private void ChangeLineColorActive(Collider other)
        {
            if (!Application.isPlaying)
                return; // 에디터 모드 무시

            if (other.CompareTag("Player"))
            {
                if (_dashedMaterial != null)
                {
                    _dashedMaterial.color = activeColor;
                }
            }
        }

        private void ChangeLineColorNormal(Collider other)
        {
            if (!Application.isPlaying)
                return;

            if (other.CompareTag("Player"))
            {
                if (_dashedMaterial != null) 
                {
                    _dashedMaterial.color = normalColor;
                }
            }
        }
    }
}
