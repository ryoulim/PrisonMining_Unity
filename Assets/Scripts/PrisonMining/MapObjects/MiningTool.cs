using System.Collections.Generic;
using UnityEngine;

namespace PrisonMining.MapObjects
{
    /// <summary>
    /// 도구 프리팹 루트에 붙이는 메인 컴포넌트.
    /// ToolHitZone + Trigger Collider를 자식에 추가해 감지 범위를 정의하세요.
    /// </summary>
    public class MiningTool : MonoBehaviour
    {
        [Header("기본 설정")]
        public string toolName;
        public AnimatorOverrideController animatorOverride;

        [Header("인벤토리")]
        [Tooltip("이 도구 장착 시 적용될 광석 최대 보유량")]
        public int maxOreCapacity = 50;

        [Header("소켓")]
        [Tooltip("부착될 캐릭터 소켓 이름. 캐릭터의 ToolSocket.socketName과 일치해야 합니다.")]
        public string socketName = "RightHand";

        [Header("타격 방식")]
        [Tooltip("true → hitInterval 간격 자동 타격 (드릴/중장비). false → 애니메이션 이벤트 타격 (곡괭이).")]
        public bool continuousHit = false;
        [Tooltip("continuousHit일 때 타격 간격 (초).")]
        public float hitInterval = 0.3f;

        [Header("IK")]
        [Tooltip("장착 시 팔 IK를 활성화합니다. (PlayerArmIK.EnableIK 호출)")]
        public bool useIK = false;
        [Header("애니메이션 오버라이드")]
        [Tooltip("true이면 이동 중에도 IsMoving=false를 강제해 Idle 애니메이션을 유지합니다. (중장비 탑승 시)")]
        public bool forceIdleAnimation = false;
        [Tooltip("왼손이 위치/회전을 따라갈 프리팹 내 Transform. 손 그립 위치를 여기서 조정하세요.")]
        public Transform ikTargetLeft;
        [Tooltip("오른손이 위치/회전을 따라갈 프리팹 내 Transform. 손 그립 위치를 여기서 조정하세요.")]
        public Transform ikTargetRight;

        [Header("사운드")]
        [Tooltip("MineZone 안에서 장착 중일 때 루프 재생할 SFX 클립 이름. (예: DrillLoop, HeavyEquipment)\n비어 있으면 루프 없음.")]
        public string loopClipName = "";

        [Header("높이 보정 (중장비용)")]
        [Tooltip("장착 시 도구 인스턴스의 로컬 Y 오프셋.\n" +
                 "장비 피벗이 중앙에 있을 때 양수값으로 올려 바퀴를 땅에 맞추세요. 0이면 미적용.")]
        public float toolLocalYOffset = 0f;
        [Tooltip("장착 시 플레이어 Visual Model의 로컬 Y 오프셋.\n" +
                 "중장비 시트 높이만큼 플레이어를 위로 올려 탑승 연출에 사용하세요. 0이면 미적용.")]
        public float playerVisualElevation = 0f;

        [Header("타격 대상")]
        [Tooltip("true → 범위 내 가장 가까운 바위 1개만 타격 (곡괭이용). false → 범위 내 전체 타격.")]
        public bool hitNearestOnly = false;
        [Tooltip("애니메이션 이벤트 타이밍에 HitZone 기준 바위 탐색 반경. HitZone 콜라이더보다 약간 크게 설정하세요.")]
        public float hitEventRange = 1.5f;

        private ToolHitZone _hitZone;
        private readonly Collider[] _eventBuffer = new Collider[32];

        private void Awake()
        {
            _hitZone = GetComponentInChildren<ToolHitZone>();
        }

        /// <summary>현재 범위 안의 타격 가능한 바위 목록을 result에 채웁니다.</summary>
        public void GetRocksInRange(List<RockNode> result, Vector3 selfPosition)
        {
            if (_hitZone == null)
            {result.Clear(); return; }

            _hitZone.GetRocks(result);

            if (hitNearestOnly && result.Count > 1)
            {
                RockNode nearest = result[0];
                float minSqr = (selfPosition - nearest.transform.position).sqrMagnitude;
                for (int i = 1; i < result.Count; i++)
                {
                    float d = (selfPosition - result[i].transform.position).sqrMagnitude;
                    if (d < minSqr) { minSqr = d; nearest = result[i]; }
                }
                result.Clear();
                result.Add(nearest);
            }
        }

        /// <summary>애니메이션 이벤트 타이밍용: HitZone 위치 기준 가장 가까운 바위를 result에 채웁니다.</summary>
        public void GetNearestRockAtHitZone(List<RockNode> result)
        {
            result.Clear();
            if (_hitZone == null) return;

            Vector3 center = _hitZone.transform.position;
            int count = Physics.OverlapSphereNonAlloc(center, hitEventRange, _eventBuffer, ~0, QueryTriggerInteraction.Collide);

            RockNode nearest = null;
            float minSqr = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var rock = _eventBuffer[i].GetComponentInParent<RockNode>();
                if (rock == null || !rock.gameObject.activeSelf || rock.IsEmerging || rock.currentHp <= 0) continue;
                float d = (center - rock.transform.position).sqrMagnitude;
                if (d < minSqr) { minSqr = d; nearest = rock; }
            }

            if (nearest != null) result.Add(nearest);
        }
    }
}
