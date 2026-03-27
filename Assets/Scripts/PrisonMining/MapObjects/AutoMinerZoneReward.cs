using UnityEngine;

namespace PrisonMining.MapObjects
{
    /// <summary>
    /// 구매 완료 시 자동 채굴 유닛을 생성하는 리워드 컴포넌트.
    /// PurchaseZone과 같은 오브젝트에 붙인 뒤,
    /// PurchaseZone.onPurchaseComplete 이벤트에 Execute()를 드래그로 연결하세요.
    /// </summary>
    public class AutoMinerZoneReward : MonoBehaviour
    {
        [Tooltip("생성할 자동 채굴 유닛 프리팹.")]
        public GameObject autoMinerPrefab;

        [Tooltip("유닛 생성 위치. null이면 이 오브젝트의 위치에 생성됩니다.")]
        public Transform spawnPoint;

        /// <summary>PurchaseZone.onPurchaseComplete에 드래그로 연결하세요.</summary>
        public void Execute()
        {
            if (autoMinerPrefab == null) return;

            Vector3 pos = spawnPoint != null ? spawnPoint.position : transform.position;
            Quaternion rot = spawnPoint != null ? spawnPoint.rotation : Quaternion.identity;
            Instantiate(autoMinerPrefab, pos, rot);
        }
    }
}
