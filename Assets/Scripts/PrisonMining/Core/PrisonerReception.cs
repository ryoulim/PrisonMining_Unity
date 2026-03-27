using System;
using System.Collections;
using UnityEngine;

namespace PrisonMining.Core
{
    /// <summary>
    /// 접수처 데스크. 죄수를 한 명씩 스폰하고 데스크 앞에서 수속 처리합니다.
    /// 수속 완료 후 Jail.GetNextSlotPosition()으로 감옥 내 슬롯을 할당받아 이동시킵니다.
    /// </summary>
    public class PrisonerReception : MonoBehaviour
    {
        [Header("Spawning")]
        public GameObject prisonerPrefab;
        public Transform  spawnPoint;
        public float      spawnInterval = 2f;

        [Header("Desk")]
        public Transform deskPoint;

        [Header("Navigation")]
        [Tooltip("체포 후 감옥까지 이동할 경로 웨이포인트 (감옥 입구까지)")]
        public Transform[] pathWaypoints;

        public event Action       OnPrisonerReady;
        public event Action<int>  OnPrisonerFulfilled;

        public Prisoner CurrentPrisoner { get; private set; }

        private int _totalSpawned = 0;  // 누적 스폰 수 (Jail.targetCount 상한)

        private void Start()
        {
            if (spawnPoint == null) spawnPoint = transform;
            if (deskPoint  == null) deskPoint  = transform;
            StartCoroutine(SpawnRoutine());
        }

        private IEnumerator SpawnRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(spawnInterval);

                if (CurrentPrisoner != null) continue;
                if (prisonerPrefab  == null) continue;

                int limit = Jail.Instance != null ? Jail.Instance.targetCount : int.MaxValue;
                if (_totalSpawned >= limit) continue;

                var obj = Instantiate(prisonerPrefab, spawnPoint.position, Quaternion.identity);
                var p   = obj.GetComponent<Prisoner>();
                if (p == null) continue;

                p.Initialize();
                CurrentPrisoner = p;
                _totalSpawned++;
                p.OnFulfilled += () => ReleasePrisoner(p);
                p.SetQueueTarget(deskPoint.position);

                yield return new WaitUntil(() => p == null || p.HasReachedTarget());
                if (p != null) OnPrisonerReady?.Invoke();
            }
        }

        private void ReleasePrisoner(Prisoner p)
        {
            if (p == null || CurrentPrisoner != p) return;

            OnPrisonerFulfilled?.Invoke(p.TotalRequiredHandcuffs);

            // Jail 슬롯 위치를 최종 목적지로 추가
            Vector3 slotPos = Jail.Instance != null
                ? Jail.Instance.GetNextSlotPosition()
                : (pathWaypoints.Length > 0
                    ? pathWaypoints[^1].position
                    : transform.position);

            p.ReleaseToPath(pathWaypoints, slotPos);
            CurrentPrisoner = null;
        }
    }
}
