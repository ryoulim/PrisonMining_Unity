using System.Collections.Generic;
using UnityEngine;

namespace PrisonMining.Core
{
    [System.Serializable]
    public class PoolEntry
    {
        [Tooltip("ItemStackDisplay의 _poolKey와 일치해야 합니다.")]
        public string key;
        public GameObject prefab;
        [Tooltip("아이템의 목표 월드 크기. ItemStackDisplay가 lossyScale 보정에 사용합니다.")]
        public Vector3 defaultScale = Vector3.one * 0.25f;
        [Tooltip("씬 로드 시 미리 생성해둘 수")]
        public int prewarmCount = 3;
    }

    /// <summary>
    /// 프리팹 기반 전역 오브젝트 풀.
    /// 인스펙터의 _entries 리스트에 key/prefab/defaultScale을 등록하거나,
    /// RegisterIfNew()로 런타임에 동적 등록 후 Get(key) / Return(obj) 로 사용합니다.
    ///
    /// 싱글턴 수명은 GameManager가 관리합니다.
    /// Instance 접근은 GameManager.Pool 브리지를 통해 제공됩니다.
    /// </summary>
    public class ObjectPoolManager : MonoBehaviour
    {
        /// <summary>GameManager.Pool 브리지를 통한 접근. 기존 호출부 변경 불필요.</summary>
        public static ObjectPoolManager Instance => GameManager.Pool;

        [SerializeField] private List<PoolEntry> _entries = new();

        [Tooltip("풀 미스 시 로그 출력 (성능 튜닝용)")]
        public bool logPoolMiss = false;

        private readonly Dictionary<string, Queue<GameObject>> _pools    = new();
        private readonly Dictionary<string, PoolEntry>         _registry = new();

        private void Awake()
        {
            // 레지스트리 구성 + 프리웜
            foreach (var entry in _entries)
            {
                if (string.IsNullOrEmpty(entry.key) || entry.prefab == null) continue;
                _registry[entry.key] = entry;
                _pools[entry.key]    = new Queue<GameObject>();
                for (int i = 0; i < entry.prewarmCount; i++)
                    _pools[entry.key].Enqueue(CreatePooled(entry));
            }
        }

        // ─────────────────────────────────────────
        // 공개 API
        // ─────────────────────────────────────────

        /// <summary>
        /// 등록된 key로 풀에서 오브젝트를 꺼냅니다. 풀이 비면 새로 생성합니다.
        /// key가 미등록이면 null을 반환하고 경고를 출력합니다.
        /// </summary>
        public GameObject Get(string key, Vector3 position, Quaternion rotation)
        {
            if (!_registry.TryGetValue(key, out var entry))
            {
                Debug.LogWarning($"[ObjectPool] 등록되지 않은 키: '{key}'");
                return null;
            }

            GameObject obj;
            if (_pools[key].Count > 0)
            {
                obj = _pools[key].Dequeue();
                obj.transform.SetParent(null);
                obj.transform.SetPositionAndRotation(position, rotation);
                obj.SetActive(true);
            }
            else
            {
                if (logPoolMiss) Debug.Log($"[ObjectPool] Pool miss: '{key}'");
                obj = CreatePooled(entry);
                obj.transform.SetParent(null);
                obj.transform.SetPositionAndRotation(position, rotation);
                obj.SetActive(true);
            }

            return obj;
        }

        /// <summary>
        /// 오브젝트를 풀에 반환합니다.
        /// PooledItem 컴포넌트가 없거나 키가 없으면 Destroy합니다.
        /// </summary>
        public void Return(GameObject obj)
        {
            if (obj == null) return;

            var tag = obj.GetComponent<PooledItem>();
            if (tag == null || !_pools.ContainsKey(tag.poolKey))
            {
                Destroy(obj);
                return;
            }

            obj.SetActive(false);
            obj.transform.SetParent(transform);
            obj.transform.localPosition = Vector3.zero;
            _pools[tag.poolKey].Enqueue(obj);
        }

        /// <summary>
        /// 등록된 key의 defaultScale을 반환합니다.
        /// ItemStackDisplay의 lossyScale 보정에 사용합니다.
        /// </summary>
        public Vector3 GetDefaultScale(string key)
            => _registry.TryGetValue(key, out var entry) ? entry.defaultScale : Vector3.one * 0.25f;

        /// <summary>
        /// 키가 미등록인 경우에만 새 풀 항목을 런타임에 등록합니다.
        /// 이미 등록된 키는 무시합니다 (중복 호출 안전).
        /// </summary>
        public void RegisterIfNew(string key, GameObject prefab, Vector3 defaultScale, int prewarmCount = 0)
        {
            if (string.IsNullOrEmpty(key) || prefab == null) return;
            if (_registry.ContainsKey(key)) return;

            var entry = new PoolEntry
            {
                key          = key,
                prefab       = prefab,
                defaultScale = defaultScale,
                prewarmCount = prewarmCount,
            };
            _registry[key] = entry;
            _pools[key]    = new Queue<GameObject>();
            for (int i = 0; i < prewarmCount; i++)
                _pools[key].Enqueue(CreatePooled(entry));
        }

        // ─────────────────────────────────────────
        // 내부 유틸리티
        // ─────────────────────────────────────────

        private GameObject CreatePooled(PoolEntry entry)
        {
            var obj = Instantiate(entry.prefab);
            obj.AddComponent<PooledItem>().poolKey = entry.key;
            obj.SetActive(false);
            obj.transform.SetParent(transform);
            return obj;
        }
    }

    /// <summary>
    /// 풀링된 오브젝트가 어느 풀에 속하는지 기록하는 마커 컴포넌트.
    /// ObjectPoolManager가 자동으로 부착합니다. 직접 부착/수정하지 마세요.
    /// </summary>
    public class PooledItem : MonoBehaviour
    {
        [HideInInspector] public string poolKey;
    }
}
