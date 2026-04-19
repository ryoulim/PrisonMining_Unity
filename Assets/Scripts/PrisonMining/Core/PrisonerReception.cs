using System;
using System.Collections;
using UnityEngine;
using Unity.Netcode;

namespace PrisonMining.Core
{
    /// <summary>
    /// 접수처 데스크. 죄수를 한 명씩 스폰하고 데스크 앞에서 수속 처리합니다.
    ///
    /// [학습 포인트 — 서버 전용 스폰]
    /// NetworkObject가 있는 프리팹은 반드시 NetworkManager.SpawnManager 경유로 스폰해야
    /// 클라이언트에게 복제됩니다. 일반 Instantiate()는 클라에서 보이지 않음.
    /// ─ 호출: NetworkObject.Spawn() — 서버만 호출 가능
    /// ─ 결과: 모든 클라에 자동 복제된 복제본 생성
    ///
    /// 이 매니저 자체도 NetworkBehaviour로 두고 IsServer 가드로 로직을 서버에서만 실행.
    /// </summary>
    public class PrisonerReception : NetworkBehaviour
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

        public override void OnNetworkSpawn()
        {
            if (spawnPoint == null) spawnPoint = transform;
            if (deskPoint  == null) deskPoint  = transform;

            // 스폰 루프는 서버에서만 돌림
            if (IsServer)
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

                // 서버에서 Instantiate → NetworkObject.Spawn() 으로 복제
                var obj = Instantiate(prisonerPrefab, spawnPoint.position, Quaternion.identity);
                var netObj = obj.GetComponent<NetworkObject>();
                if (netObj == null)
                {
                    Debug.LogError("[PrisonerReception] Prisoner prefab에 NetworkObject가 없습니다.");
                    Destroy(obj);
                    continue;
                }
                netObj.Spawn();

                var p = obj.GetComponent<Prisoner>();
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
            if (!IsServer) return;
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
