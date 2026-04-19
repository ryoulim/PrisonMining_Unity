using System.Collections;
using UnityEngine;
using DG.Tweening;
using PrisonMining.Core;

namespace PrisonMining.MapObjects
{
    /// <summary>
    /// 바위 오브젝트 (네트워크 동기화 — RockSpawner 인덱스 기반).
    ///
    /// 각 돌은 네트워크 오브젝트가 아니라 로컬 시각 오브젝트. 실제 상태 변경은
    /// 자신의 인덱스를 RockSpawner.RequestMine(index)로 넘겨 서버에 요청합니다.
    /// 파괴/리스폰 비주얼은 RockSpawner가 ClientRpc로 모든 클라에 브로드캐스트.
    /// </summary>
    public class RockNode : MonoBehaviour
    {
        private RockSpawner parentSpawner;
        private Vector3 originalSpawnPosition;
        private int _indexInSpawner = -1;

        [Header("Rock Properties")]
        public int currentHp = 3;

        [Header("Spawn Animation")]
        public float emergeDepth = 1f;
        public float emergeDuration = 0.6f;

        [Header("Destruction")]
        public GameObject destructionParticlePrefab;
        [SerializeField] private string _vfxPoolKey = "RockBreakVFX";
        [SerializeField] private float _vfxReturnDelay = 3f;
        public int chunkCount = 8;
        public float chunkForce = 5f;
        public float chunkLifetime = 1.5f;

        private bool _isEmerging = false;
        public bool IsEmerging => _isEmerging;

        // RockSpawner가 돌을 생성할 때 가장 먼저 호출
        public void InitializeNode(RockSpawner spawner, Vector3 myPos, int indexInSpawner)
        {
            parentSpawner        = spawner;
            originalSpawnPosition = myPos;
            _indexInSpawner       = indexInSpawner;
        }

        private void Start()
        {
            if (destructionParticlePrefab != null)
                ObjectPoolManager.Instance?.RegisterIfNew(_vfxPoolKey, destructionParticlePrefab, Vector3.one);
        }

        public void Emerge()
        {
            _isEmerging = true;
            transform.position = originalSpawnPosition - Vector3.up * emergeDepth;
            transform.DOMove(originalSpawnPosition, emergeDuration)
                .SetEase(Ease.OutCubic)
                .OnComplete(() => _isEmerging = false);
        }

        /// <returns>true: 채굴 요청 전송됨, false: 솟아오르는 중 등으로 무시됨</returns>
        public bool TakeDamage(int damageAmount, float soundVolumeScale = 1f)
        {
            if (_isEmerging) return false;

            // 네트워크 환경: 서버에 채굴 요청만 전송. 실제 파괴는 ClientRpc로 복제됨.
            // 싱글플레이: RockSpawner가 서버이므로 즉시 처리됨.
            if (parentSpawner != null && _indexInSpawner >= 0)
            {
                parentSpawner.RequestMine(_indexInSpawner);
                return true;
            }

            // 폴백 (스포너 참조가 없는 오래된 돌): 로컬 OnMined
            OnMinedVisual(soundVolumeScale);
            return true;
        }

        /// <summary>
        /// 로컬 비주얼 재생 (파괴 VFX + 사운드). 상태 변경은 포함하지 않음.
        /// RockSpawner.DestroyRockClientRpc가 모든 클라에서 호출.
        /// </summary>
        public void OnMinedVisual(float soundVolumeScale = 1f)
        {
            SoundManager.Instance?.PlayOneShot("RockBreak", soundVolumeScale);
            SpawnDestructionEffect();
        }

        /// <summary>레거시 호환용 (TakeDamage를 거치지 않는 경로가 있다면 직접 호출 가능).</summary>
        public void OnMined(float soundVolumeScale = 1f)
        {
            if (parentSpawner != null && _indexInSpawner >= 0)
                parentSpawner.RequestMine(_indexInSpawner);
            else
                OnMinedVisual(soundVolumeScale);
        }

        public void ResetNode()
        {
            currentHp = 3;
            _isEmerging = false;
        }

        // ─────────────────────────────────────────
        // 파괴 이펙트 (로컬)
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

            // 절차적 파편 생성 (폴백)
            var rockRenderer = GetComponentInChildren<Renderer>();
            Color chunkColor = rockRenderer != null ? rockRenderer.material.color : Color.gray;

            for (int i = 0; i < chunkCount; i++)
            {
                GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chunk.transform.position   = transform.position + Random.insideUnitSphere * 0.3f;
                chunk.transform.localScale = Vector3.one * Random.Range(0.1f, 0.25f);

                var col = chunk.GetComponent<Collider>();
                if (col != null) Destroy(col);

                var rend = chunk.GetComponent<Renderer>();
                if (rend != null) rend.material.color = chunkColor;

                var rb = chunk.AddComponent<Rigidbody>();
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
