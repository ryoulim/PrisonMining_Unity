using UnityEngine;
using Unity.Netcode;
using System.Collections;
using System.Collections.Generic;

namespace PrisonMining.MapObjects
{
    /// <summary>
    /// 바위 스포너 (네트워크 동기화).
    ///
    /// [학습 포인트 — 인덱스 기반 RPC 동기화]
    /// 수백 개의 돌 각각에 NetworkObject를 붙이면 네트워크 오버헤드가 큽니다.
    /// 대신 "모든 클라이언트가 같은 자리에 로컬로 돌을 스폰" 하고,
    /// 채굴/리스폰 이벤트만 인덱스로 서버-클라 동기화합니다.
    ///
    /// 흐름:
    ///   1. 각 클라가 Start()에서 로컬 돌 배치 (결정적 좌표)
    ///   2. 플레이어가 돌 채굴 시도 → RockNode.TakeDamage → spawner.RequestMineServerRpc(index)
    ///   3. 서버가 중복 방지 확인 → DestroyRockClientRpc(index) 브로드캐스트
    ///   4. 모든 클라가 해당 인덱스 돌을 파괴 비주얼 + 비활성화
    ///   5. 서버가 respawnDelay 후 RespawnRockClientRpc(index) 브로드캐스트
    ///
    /// 이 패턴은 "월드 오브젝트가 많고, 상태 변경 이벤트가 드문" 경우 효과적입니다.
    /// </summary>
    public class RockSpawner : NetworkBehaviour
    {
        [Header("Spawn Settings")]
        public GameObject rockPrefab;
        public int columns = 8;
        public int rows = 5;

        public float respawnDelay = 3f;
        private Transform rockContainer;

        private readonly List<RockNode> _rocks = new();                 // 인덱스 순서 고정
        private readonly HashSet<int>    _destroyedIndices = new();     // 서버에서 중복 방지

        private void Start()
        {
            if (rockContainer == null)
                rockContainer = new GameObject(gameObject.name + "_RockContainer").transform;

            float totalWidth = transform.localScale.x;
            float totalDepth = transform.localScale.z;
            float widthStep = totalWidth / columns;
            float depthStep = totalDepth / rows;

            Vector3 centerPos = transform.position;
            Vector3 startPos = new Vector3(
                centerPos.x - (totalWidth / 2f),
                centerPos.y,
                centerPos.z - (totalDepth / 2f)
            );

            float offsetX = widthStep / 2f;
            float offsetZ = depthStep / 2f;
            float spawnY = startPos.y;

            for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                Vector3 spawnPos = new Vector3(
                    startPos.x + (c * widthStep) + offsetX,
                    spawnY,
                    startPos.z + (r * depthStep) + offsetZ
                );
                SpawnRockAt(spawnPos, _rocks.Count);
            }
        }

        private void SpawnRockAt(Vector3 spawnPos, int index)
        {
            if (rockPrefab == null) return;

            GameObject rockInstance = Instantiate(rockPrefab, spawnPos, Quaternion.identity, rockContainer);
            RockNode node = rockInstance.GetComponent<RockNode>();
            if (node == null) node = rockInstance.AddComponent<RockNode>();

            node.InitializeNode(this, spawnPos, index);
            _rocks.Add(node);
            node.Emerge();
        }

        // ─────────────────────────────────────────
        // 네트워크 API — RockNode가 채굴 요청을 보냄
        // ─────────────────────────────────────────

        /// <summary>RockNode가 로컬에서 호출. 서버에 채굴 요청 전달.</summary>
        public void RequestMine(int rockIndex)
        {
            RequestMineServerRpc(rockIndex);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestMineServerRpc(int rockIndex)
        {
            // 이미 파괴된 돌이면 중복 채굴 거부 (레이스 컨디션 방지)
            if (_destroyedIndices.Contains(rockIndex)) return;
            _destroyedIndices.Add(rockIndex);

            DestroyRockClientRpc(rockIndex);

            // 서버에서 respawn 타이머 관리
            StartCoroutine(ServerRespawnRoutine(rockIndex));
        }

        [ClientRpc]
        private void DestroyRockClientRpc(int rockIndex)
        {
            if (rockIndex < 0 || rockIndex >= _rocks.Count) return;
            var rock = _rocks[rockIndex];
            if (rock == null) return;
            rock.OnMinedVisual();        // VFX + 사운드 로컬 재생
            rock.gameObject.SetActive(false);
        }

        private IEnumerator ServerRespawnRoutine(int rockIndex)
        {
            yield return new WaitForSeconds(respawnDelay);
            _destroyedIndices.Remove(rockIndex);
            RespawnRockClientRpc(rockIndex);
        }

        [ClientRpc]
        private void RespawnRockClientRpc(int rockIndex)
        {
            if (rockIndex < 0 || rockIndex >= _rocks.Count) return;
            var rock = _rocks[rockIndex];
            if (rock == null) return;
            rock.ResetNode();
            rock.gameObject.SetActive(true);
            rock.Emerge();
        }
    }
}
