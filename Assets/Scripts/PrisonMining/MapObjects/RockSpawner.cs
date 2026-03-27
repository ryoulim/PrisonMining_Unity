using UnityEngine;
using System.Collections;

namespace PrisonMining.MapObjects
{
    public class RockSpawner : MonoBehaviour
    {
        [Header("Spawn Settings")]
        public GameObject rockPrefab;   // 스폰할 광물 프리팹
        public int columns = 8;         // 한 줄당 배치할 돌의 개수(8개)
        public int rows = 5;            // 세로 줄 수 (영역 길이에 맞춤)
        
        public float respawnDelay = 3f; // 파괴 후 바위가 리스폰되는 시간(초)
        private Transform rockContainer;

        private void Start()
        {
            // 부모의 불균형한 Scale 때문에 자식으로 생성된 돌의 비율이 찌그러지는 현상을 막기 위해
            // 스케일이 (1,1,1)인 순수한 빈 오브젝트를 하나 만들어 돌들을 담아둡니다.
            if (rockContainer == null)
            {
                rockContainer = new GameObject(gameObject.name + "_RockContainer").transform;
            }

            // BoxCollider 대신 Transform의 크기(Scale)와 위치(Position)만을 이용해 영역 계산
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
            {
                for (int c = 0; c < columns; c++)
                {
                    Vector3 spawnPos = new Vector3(
                        startPos.x + (c * widthStep) + offsetX, 
                        spawnY, 
                        startPos.z + (r * depthStep) + offsetZ
                    );

                    SpawnRockAt(spawnPos);
                }
            }
        }

        private void SpawnRockAt(Vector3 spawnPos)
        {
            if (rockPrefab == null) return;

            // 기존에는 transform(MineZone)의 자식으로 들어가 MineZone의 가로 세로 Scale을 물려받아 길게 찌그러졌음.
            // 이제는 1,1,1 비율을 가진 안전한 rockContainer 자식으로 들어가 본연의 5.8 크기를 그대로 유지함
            GameObject rockInstance = Instantiate(rockPrefab, spawnPos, Quaternion.identity, rockContainer);
            
            RockNode node = rockInstance.GetComponent<RockNode>();
            if (node == null) node = rockInstance.AddComponent<RockNode>();

            node.InitializeNode(this, spawnPos);
            node.Emerge();
        }

        // 객체가 채굴되었을 때 풀링 방식으로 비활성화 처리
        public void HandleRockDestroyed(RockNode rock)
        {
            // 완전히 지우지 않고 화면에서만 임시로 안 보이게 끔 (오브젝트 풀링 기술)
            rock.gameObject.SetActive(false);
            
            // 재생성 딜레이만큼 대기 후 같은 돌을 그대로 다시 켜는 코루틴 시작
            StartCoroutine(RespawnRoutine(rock));
        }

        private IEnumerator RespawnRoutine(RockNode rock)
        {
            yield return new WaitForSeconds(respawnDelay);
            
            // 다시 활성화될 때 체력을 꽉 채우고 화면에 표시
            rock.ResetNode();
            rock.gameObject.SetActive(true);
            rock.Emerge();
        }
    }
}
