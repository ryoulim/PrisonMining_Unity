using System.Collections.Generic;
using UnityEngine;

namespace PrisonMining.MapObjects
{
    /// <summary>
    /// 도구 프리팹에 붙이는 채굴 범위 감지 컴포넌트.
    /// 같은 오브젝트의 Collider 형태를 읽어 Physics.Overlap* 폴링으로 바위를 감지합니다.
    /// 바위 콜라이더가 isTrigger여도 정상 감지됩니다.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ToolHitZone : MonoBehaviour
    {
        private Collider _col;
        private readonly Collider[] _overlapBuffer = new Collider[32];

        private void Awake()
        {
            _col = GetComponent<Collider>();
            _col.isTrigger = true; // 물리 충돌 방지
        }

        /// <summary>현재 범위 안의 유효한 바위 목록을 result에 채웁니다.</summary>
        public void GetRocks(List<RockNode> result)
        {
            result.Clear();
            int count = QueryOverlap();
            for (int i = 0; i < count; i++)
            {
                var rock = _overlapBuffer[i].GetComponentInParent<RockNode>();
                if (rock != null && rock.gameObject.activeSelf && !rock.IsEmerging
                    && rock.currentHp > 0 && !result.Contains(rock))
                    result.Add(rock);
            }
        }

        private int QueryOverlap()
        {
            if (_col is SphereCollider sphere)
            {
                Vector3 center = transform.TransformPoint(sphere.center);
                float scale = Mathf.Max(transform.lossyScale.x, transform.lossyScale.y, transform.lossyScale.z);
                return Physics.OverlapSphereNonAlloc(center, sphere.radius * scale,
                    _overlapBuffer, ~0, QueryTriggerInteraction.Collide);
            }

            if (_col is CapsuleCollider cap)
            {
                GetCapsulePoints(cap, out Vector3 p0, out Vector3 p1, out float radius);
                return Physics.OverlapCapsuleNonAlloc(p0, p1, radius,
                    _overlapBuffer, ~0, QueryTriggerInteraction.Collide);
            }

            if (_col is BoxCollider box)
            {
                Vector3 center = transform.TransformPoint(box.center);
                Vector3 half = Vector3.Scale(box.size * 0.5f, transform.lossyScale);
                return Physics.OverlapBoxNonAlloc(center, half,
                    _overlapBuffer, transform.rotation, ~0, QueryTriggerInteraction.Collide);
            }

            return 0;
        }

        private void GetCapsulePoints(CapsuleCollider cap, out Vector3 p0, out Vector3 p1, out float radius)
        {
            Vector3 center = transform.TransformPoint(cap.center);
            float scale = Mathf.Max(transform.lossyScale.x, transform.lossyScale.y, transform.lossyScale.z);
            radius = cap.radius * scale;
            float halfHeight = Mathf.Max(0f, cap.height * 0.5f * scale - radius);
            Vector3 axis = cap.direction switch { 0 => transform.right, 1 => transform.up, _ => transform.forward };
            p0 = center + axis * halfHeight;
            p1 = center - axis * halfHeight;
        }
    }
}
