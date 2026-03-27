using UnityEngine;
using System.Collections.Generic;
using PrisonMining.Player;
using DG.Tweening; // DOTween 활용을 위해 네임스페이스 추가

namespace PrisonMining.Core
{
    [System.Serializable]
    public class FacilityUnlockCondition
    {
        public string facilityName = "New Facility Pad";
        
        [Header("Target Object")]
        [Tooltip("조건 달성 시 활성화할 발판(Zone) 오브젝트")]
        public GameObject targetZoneObj; 

        [Header("Unlock Requirements")]
        public int requiredOres = 0;
        public long requiredMoney = 0;
        public int requiredPrisoners = 0;
        
        [HideInInspector]
        public bool isUnlocked = false;

        // DOTween 등 연출 복원을 위해 기억해둘 원래 스케일
        [HideInInspector]
        public Vector3 originalScale; 
    }

    /// <summary>
    /// [Manager] 조건 달성 시 비활성화된 발판들을 통째로 켜고 등장 연출(DOTween)을 재생하는 클래스
    /// </summary>
    public class FacilityManager : MonoBehaviour
    {
        /// <summary>GameManager.Facility 브리지를 통한 접근. 기존 호출부 변경 불필요.</summary>
        public static FacilityManager Instance => GameManager.Facility;

        [Header("Unlockable Pads / Zones")]
        public List<FacilityUnlockCondition> unlockConditions = new List<FacilityUnlockCondition>();

        private PlayerInventory _inventory;
        private PrisonManager _prisonManager;

        private void Start()
        {
            _inventory = PlayerInventory.Instance;
            _prisonManager = PrisonManager.Instance;

            if (_inventory != null) _inventory.OnInventoryChanged += CheckUnlockConditions;
            if (_prisonManager != null) _prisonManager.OnPrisonDataChanged += CheckUnlockConditions;

            // 시작 시 모든 존 오브젝트 설정 (크기 기록 및 숨김 처리)
            foreach (var condition in unlockConditions)
            {
                if (condition.targetZoneObj != null)
                {
                    // 1. 에디터에서 자유롭게 찌그러뜨려둔 원래 타겟 스케일 백업
                    condition.originalScale = condition.targetZoneObj.transform.localScale;

                    if (!condition.isUnlocked)
                    {
                        // 2. 캔버스만이 아니라 게임 오브젝트 전체 통짜 비활성화
                        condition.targetZoneObj.SetActive(false);
                    }
                }
            }
            
            CheckUnlockConditions();
        }

        private void CheckUnlockConditions()
        {
            foreach (var condition in unlockConditions)
            {
                if (condition.isUnlocked || condition.targetZoneObj == null) continue;

                bool oreMet = (_inventory == null && condition.requiredOres == 0) || 
                              (_inventory != null && _inventory.Ores >= condition.requiredOres);
                              
                bool moneyMet = (_inventory == null && condition.requiredMoney == 0) || 
                                (_inventory != null && _inventory.Money >= condition.requiredMoney);
                                
                bool prisonerMet = (_prisonManager == null && condition.requiredPrisoners == 0) || 
                                   (_prisonManager != null && _prisonManager.CapturedPrisoners >= condition.requiredPrisoners);

                if (oreMet && moneyMet && prisonerMet)
                {
                    UnlockFacilityPad(condition);
                }
            }
        }

        /// <summary>
        /// 모든 조건을 충족하여 대상 오브젝트를 세상에 꺼내고 띠용 연출
        /// </summary>
        private void UnlockFacilityPad(FacilityUnlockCondition condition)
        {
            condition.isUnlocked = true;
            
            // 오브젝트를 켜기 직전, 스케일을 완전한 점(Zero) 상태로 만듭니다.
            condition.targetZoneObj.transform.localScale = Vector3.zero;
            condition.targetZoneObj.SetActive(true);

            // DOTween을 활용해 0에서부터 백업해둔 기존 크기까지 0.3초간 커지며 튕기는 연출 적용
            condition.targetZoneObj.transform
                .DOScale(condition.originalScale, 0.3f)
                .SetEase(Ease.OutBack);

            Debug.Log($"<color=cyan>[진행도 해금]</color> {condition.facilityName} 구역이 '띠용' 하고 나타났습니다!");
        }

        private void OnDestroy()
        {
            if (_inventory != null) _inventory.OnInventoryChanged -= CheckUnlockConditions;
            if (_prisonManager != null) _prisonManager.OnPrisonDataChanged -= CheckUnlockConditions;
        }
    }
}
