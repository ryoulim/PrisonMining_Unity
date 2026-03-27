using System.Collections;
using UnityEngine;
using DG.Tweening;
using PrisonMining.Core;

namespace PrisonMining.MapObjects
{
    public class RockNode : MonoBehaviour
    {
        private RockSpawner parentSpawner;
        private Vector3 originalSpawnPosition;

        [Header("Rock Properties")]
        public int currentHp = 3;

        [Header("Spawn Animation")]
        [Tooltip("땅 아래로 묻히는 깊이 (솟아오르기 시작점)")]
        public float emergeDepth = 1f;
        [Tooltip("솟아오르는 데 걸리는 시간 (초)")]
        public float emergeDuration = 0.6f;

        [Header("Destruction")]
        [Tooltip("파괴 시 스폰할 파티클 프리팹. null이면 절차적 파편 생성.")]
        public GameObject destructionParticlePrefab;
        [Tooltip("파티클 VFX 풀 키 (같은 프리팹을 사용하는 모든 RockNode는 동일한 키 사용)")]
        [SerializeField] private string _vfxPoolKey = "RockBreakVFX";
        [Tooltip("VFX 자동 반환까지 대기 시간 (초). 파티클 지속 시간보다 길게 설정하세요.")]
        [SerializeField] private float _vfxReturnDelay = 3f;
        [Tooltip("절차적 파편 개수 (파티클 프리팹이 없을 때 사용)")]
        public int chunkCount = 8;
        [Tooltip("파편 폭발력")]
        public float chunkForce = 5f;
        [Tooltip("파편 자동 소멸 시간 (초)")]
        public float chunkLifetime = 1.5f;

        private bool _isEmerging = false;
        public bool IsEmerging => _isEmerging;

        // RockSpawner가 돌을 생성할 때 가장 먼저 호출
        public void InitializeNode(RockSpawner spawner, Vector3 myPos)
        {
            parentSpawner = spawner;
            originalSpawnPosition = myPos;
        }

        private void Start()
        {
            // 파티클 프리팹이 있으면 풀에 런타임 등록 (이미 등록된 경우 무시)
            if (destructionParticlePrefab != null)
                ObjectPoolManager.Instance?.RegisterIfNew(_vfxPoolKey, destructionParticlePrefab, Vector3.one);
        }

        /// <summary>
        /// 땅에서 솟아오르는 스폰 애니메이션을 실행합니다.
        /// 완전히 솟아오를 때까지 플레이어와 상호작용 불가.
        /// </summary>
        public void Emerge()
        {
            _isEmerging = true;
            transform.position = originalSpawnPosition - Vector3.up * emergeDepth;
            transform.DOMove(originalSpawnPosition, emergeDuration)
                .SetEase(Ease.OutCubic)
                .OnComplete(() => _isEmerging = false);
        }

        /// <returns>true: 돌이 파괴됨, false: 아직 HP 남음</returns>
        public bool TakeDamage(int damageAmount, float soundVolumeScale = 1f)
        {
            if (_isEmerging) return false;
            currentHp -= damageAmount;

            if (currentHp <= 0)
            {
                OnMined(soundVolumeScale);
                return true;
            }
            return false;
        }

        public void OnMined(float soundVolumeScale = 1f)
        {
            SoundManager.Instance?.PlayOneShot("RockBreak", soundVolumeScale);
            SpawnDestructionEffect();

            if (parentSpawner != null)
                parentSpawner.HandleRockDestroyed(this);
        }

        public void ResetNode()
        {
            currentHp = 3;
            _isEmerging = false;
        }


        // ─────────────────────────────────────────
        // 파괴 이펙트
        // ─────────────────────────────────────────

        private void SpawnDestructionEffect()
        {
            if (destructionParticlePrefab != null)
            {
                var pool = ObjectPoolManager.Instance;
                var vfx  = pool != null
                    ? pool.Get(_vfxPoolKey, transform.position, Quaternion.identity)
                    : Instantiate(destructionParticlePrefab, transform.position, Quaternion.identity);

                if (vfx != null)
                {
                    foreach (var ps in vfx.GetComponentsInChildren<ParticleSystem>())
                        ps.Play();
                    StartCoroutine(ReturnVfxAfterDelay(vfx, _vfxReturnDelay));
                }
                return;
            }

            // 절차적 파편 생성
            var rockRenderer = GetComponentInChildren<Renderer>();
            Color chunkColor = rockRenderer != null ? rockRenderer.material.color : Color.gray;

            for (int i = 0; i < chunkCount; i++)
            {
                GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chunk.transform.position   = transform.position + Random.insideUnitSphere * 0.3f;
                chunk.transform.localScale = Vector3.one * Random.Range(0.1f, 0.25f);

                // 충돌 제거
                var col = chunk.GetComponent<Collider>();
                if (col != null) Destroy(col);

                // 색상 적용
                var rend = chunk.GetComponent<Renderer>();
                if (rend != null) rend.material.color = chunkColor;

                // 물리 폭발 적용
                var rb  = chunk.AddComponent<Rigidbody>();
                Vector3 dir = (chunk.transform.position - transform.position).normalized + Vector3.up * 0.5f;
                rb.AddForce(dir.normalized * chunkForce, ForceMode.Impulse);
                rb.AddTorque(Random.insideUnitSphere * chunkForce, ForceMode.Impulse);

                Destroy(chunk, chunkLifetime);
            }
        }

        private IEnumerator ReturnVfxAfterDelay(GameObject vfx, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (vfx == null) yield break;

            var pool = ObjectPoolManager.Instance;
            if (pool != null)
                pool.Return(vfx);
            else
                Destroy(vfx);
        }
    }
}
