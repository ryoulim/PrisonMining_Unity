using System;
using System.Collections.Generic;
using DG.Tweening;
using PrisonMining.Core;
using PrisonMining.Network;
using Unity.Netcode;
using UnityEngine;


namespace PrisonMining.MapObjects
{
    /// <summary>
    /// 아이템을 spacing 간격으로 쌓아 시각화 (네트워크 동기화).
    ///
    /// [학습 포인트 — 하이브리드 모델]
    /// ─ 서버가 모든 Add/Remove/MoveTo 상태 변경의 유일한 권위 (IsServer 가드)
    /// ─ 서버가 변경할 때 `_count` NetworkVariable을 업데이트
    /// ─ 클라이언트는 NetworkVariable OnValueChanged로 로컬 스택을 동기화 (단순 pop/push, 비행 애니메이션 없음)
    /// ─ 호스트/서버에서는 기존 비주얼이 그대로 보이고, 리모트 클라에서는 "텔레포트" 형태로 스택 갱신됨
    ///
    /// NGO에서 "완벽한 연출 일치"까지 하려면 MoveTo 이벤트를 ClientRpc로 같이 브로드캐스트해야 하지만
    /// 학습 목적이라 상태 일치에만 집중했습니다.
    /// </summary>
    public class ItemStackDisplay : NetworkBehaviour
    {
        [Header("Layout")]
        public Vector3 spacing = new(0, 0.3f, 0);
        public int columns = 1;
        public int rows = 1;

        [Header("Pool")]
        [SerializeField] private string _poolKey = "";

        [Header("Animation")]
        public float addDuration    = 0.15f;
        public float removeDuration = 0.15f;
        public float flyDuration    = 0.2f;
        public float speedScaleCoeff = 0.1f;

        // 서버 권위 스택 카운트. 클라이언트는 읽기만.
        private readonly NetworkVariable<int> _replicatedCount =
            new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly List<GameObject> _stack = new();
        private int _pendingCount = 0;

        public int    StackCount => _stack.Count;
        public string PoolKey    => _poolKey;

        // ─────────────────────────────────────────
        // 네트워크 라이프사이클
        // ─────────────────────────────────────────

        public override void OnNetworkSpawn()
        {
            _replicatedCount.OnValueChanged += OnCountReplicated;

            // 접속 시점에 서버 카운트와 로컬 비주얼 맞추기
            if (!IsServer)
                ReconcileLocalStack(_replicatedCount.Value);
        }

        public override void OnNetworkDespawn()
        {
            _replicatedCount.OnValueChanged -= OnCountReplicated;
        }

        /// <summary>
        /// 서버의 NetworkVariable 값이 바뀌면 모든 클라에서 호출. 서버/호스트는 이미
        /// 직접 Add/Remove 한 상태이므로 현재 스택 수와 target을 비교해 실제로 달라진 경우만 보정.
        /// </summary>
        private void OnCountReplicated(int previous, int current)
        {
            if (IsServer) return;                     // 서버/호스트는 이미 로컬에서 변경 수행
            ReconcileLocalStack(current);
        }

        /// <summary>로컬 스택 수를 target으로 맞춤 (비주얼 동기화용 즉시 add/remove).</summary>
        private void ReconcileLocalStack(int target)
        {
            int current = _stack.Count;
            int delta = target - current;
            if (delta > 0) for (int i = 0; i < delta; i++) InternalAddVisualOnly();
            else           for (int i = 0; i < -delta; i++) InternalRemoveVisualOnly();
        }

        // ─────────────────────────────────────────
        // 공개 API — 서버에서만 호출 (NetAuthority 가드)
        // ─────────────────────────────────────────

        public void Remove(Transform flyTarget = null, Action onComplete = null)
        {
            if (!NetAuthority.IsServerOrOffline) { onComplete?.Invoke(); return; }
            if (_stack.Count == 0) { onComplete?.Invoke(); return; }

            int countBeforeRemoval = _stack.Count;
            int top = countBeforeRemoval - 1;
            var item = _stack[top];
            _stack.RemoveAt(top);
            if (IsSpawned && IsServer) _replicatedCount.Value = _stack.Count;

            if (item == null) { onComplete?.Invoke(); return; }
            item.transform.SetParent(null, worldPositionStays: true);

            if (flyTarget != null)
            {
                float dur = GetScaledFlyDuration(countBeforeRemoval);
                item.transform.DOMove(flyTarget.position, dur)
                    .SetEase(Ease.Linear)
                    .OnComplete(() => { ReturnToPool(item); onComplete?.Invoke(); });
            }
            else
            {
                item.transform.DOScale(Vector3.zero, removeDuration)
                    .SetEase(Ease.InBack)
                    .OnComplete(() => { ReturnToPool(item); onComplete?.Invoke(); });
            }
        }

        public void Add(GameObject item = null, Action onComplete = null, float flyDurationOverride = -1f)
        {
            if (!NetAuthority.IsServerOrOffline) { onComplete?.Invoke(); return; }

            if (item == null)
            {
                item = ObjectPoolManager.Instance?.Get(_poolKey, transform.position, Quaternion.identity);
                if (item == null) { onComplete?.Invoke(); return; }

                var scale = GetCompensatedScale();
                item.transform.SetParent(transform, worldPositionStays: false);
                item.transform.localPosition = SlotLocalPosition(_stack.Count);
                item.transform.localRotation = Quaternion.identity;
                item.transform.localScale    = Vector3.zero;
                _stack.Add(item);
                if (IsSpawned && IsServer) _replicatedCount.Value = _stack.Count;

                item.transform.DOScale(scale, addDuration)
                    .OnComplete(() =>
                    {
                        item?.transform.DOPunchScale(scale * 0.3f, 0.25f, 5, 0.5f)
                                .OnComplete(() => onComplete?.Invoke());
                    });
            }
            else
            {
                int slot = _stack.Count + _pendingCount;
                _pendingCount++;
                Vector3 dest  = transform.TransformPoint(SlotLocalPosition(slot));
                var scale = GetCompensatedScale();
                float dur = flyDurationOverride > 0f ? flyDurationOverride : GetScaledFlyDuration(slot);

                item.transform.DOMove(dest, dur)
                    .SetEase(Ease.Linear)
                    .OnComplete(() =>
                    {
                        _pendingCount = Mathf.Max(0, _pendingCount - 1);
                        if (item == null) { onComplete?.Invoke(); return; }

                        item.transform.SetParent(transform, worldPositionStays: false);
                        item.transform.localPosition = SlotLocalPosition(_stack.Count);
                        item.transform.localRotation = Quaternion.identity;
                        item.transform.localScale    = scale;
                        _stack.Add(item);
                        if (IsSpawned && IsServer) _replicatedCount.Value = _stack.Count;

                        onComplete?.Invoke();
                        item.transform.DOPunchScale(scale * 0.3f, 0.25f, 5, 0.5f);
                    });
            }
        }

        public bool MoveTo(ItemStackDisplay target, Action onArrival = null)
        {
            if (!NetAuthority.IsServerOrOffline) return false;
            if (target == null || target == this)   return false;
            if (_poolKey != target._poolKey)        return false;
            if (_stack.Count == 0)                  return false;

            float dur = GetScaledFlyDuration(_stack.Count);

            int top  = _stack.Count - 1;
            var item = _stack[top];
            Vector3 worldPos = item != null ? item.transform.position : transform.position;
            _stack.RemoveAt(top);
            if (IsSpawned && IsServer) _replicatedCount.Value = _stack.Count;

            if (item == null) return false;

            // 원격 클라에서 "고스트 비행" 애니메이션 재생 (서버는 아래 target.Add로 real 아이템이 감)
            if (IsSpawned && IsServer)
                GhostFlyClientRpc(new NetworkBehaviourReference(target), worldPos, dur);

            item.transform.SetParent(null, worldPositionStays: true);
            item.transform.DOKill();
            target.Add(item, onComplete: onArrival, flyDurationOverride: dur);
            return true;
        }

        /// <summary>
        /// 서버에서 브로드캐스트. 원격 클라는 "풀에서 임시 아이템 꺼내 → target까지 비행 → 풀 반환" 하는
        /// 순수 비주얼 오버레이 재생. 실제 스택 카운트는 NetworkVariable 복제가 따로 처리합니다.
        /// </summary>
        [ClientRpc]
        private void GhostFlyClientRpc(NetworkBehaviourReference targetRef, Vector3 fromWorldPos, float duration)
        {
            if (IsServer) return;  // 서버는 이미 실제 MoveTo로 비행을 실행함
            if (!targetRef.TryGet(out ItemStackDisplay target)) return;

            var item = ObjectPoolManager.Instance?.Get(_poolKey, fromWorldPos, Quaternion.identity);
            if (item == null) return;

            item.transform.DOMove(target.transform.position, duration)
                .SetEase(Ease.Linear)
                .OnComplete(() =>
                {
                    if (item != null) ObjectPoolManager.Instance?.Return(item);
                });
        }

        // ─────────────────────────────────────────
        // 비주얼 전용 (클라이언트 보정)
        // ─────────────────────────────────────────

        private void InternalAddVisualOnly()
        {
            var item = ObjectPoolManager.Instance?.Get(_poolKey, transform.position, Quaternion.identity);
            if (item == null) return;

            var scale = GetCompensatedScale();
            item.transform.SetParent(transform, worldPositionStays: false);
            item.transform.localPosition = SlotLocalPosition(_stack.Count);
            item.transform.localRotation = Quaternion.identity;
            item.transform.localScale    = scale;
            _stack.Add(item);
        }

        private void InternalRemoveVisualOnly()
        {
            if (_stack.Count == 0) return;
            int top = _stack.Count - 1;
            var item = _stack[top];
            _stack.RemoveAt(top);
            if (item != null) ReturnToPool(item);
        }

        // ─────────────────────────────────────────
        // 유틸리티
        // ─────────────────────────────────────────

        public float GetScaledDuration(float baseDuration)
            => speedScaleCoeff > 0f ? baseDuration / (1f + _stack.Count * speedScaleCoeff) : baseDuration;

        private float GetScaledFlyDuration(int count)
            => speedScaleCoeff > 0f ? flyDuration / (1f + count * speedScaleCoeff) : flyDuration;

        private Vector3 SlotLocalPosition(int slot)
        {
            int cols = Mathf.Max(1, columns);
            int rws  = Mathf.Max(1, rows);
            if (cols == 1 && rws == 1)
                return spacing * slot;

            int gridSize = cols * rws;
            int layer    = slot / gridSize;
            int gridIdx  = slot % gridSize;
            int row      = gridIdx / cols;
            int col      = gridIdx % cols;
            float centerX = (cols - 1) * spacing.x * 0.5f;
            float centerZ = (rws  - 1) * spacing.z * 0.5f;
            return new Vector3(col * spacing.x - centerX, layer * spacing.y, row * spacing.z - centerZ);
        }

        private Vector3 GetCompensatedScale()
        {
            Vector3 d  = ObjectPoolManager.Instance?.GetDefaultScale(_poolKey) ?? Vector3.one * 0.25f;
            Vector3 ls = transform.lossyScale;
            return new Vector3(
                d.x / (ls.x != 0f ? ls.x : 1f),
                d.y / (ls.y != 0f ? ls.y : 1f),
                d.z / (ls.z != 0f ? ls.z : 1f));
        }

        private static void ReturnToPool(GameObject obj)
        {
            if (obj == null) return;
            if (ObjectPoolManager.Instance != null && obj.GetComponent<PooledItem>() != null)
                ObjectPoolManager.Instance.Return(obj);
            else
                Destroy(obj);
        }
    }
}
