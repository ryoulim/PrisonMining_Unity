using System;
using System.Collections.Generic;
using DG.Tweening;
using PrisonMining.Core;
using UnityEngine;


namespace PrisonMining.MapObjects
{
    /// <summary>
    /// 아이템을 spacing 간격으로 쌓아 시각화하는 컴포넌트.
    /// 로컬 오프셋은 이 Transform의 위치로 조정하세요.
    /// </summary>
    public class ItemStackDisplay : MonoBehaviour
    {
        [Header("Layout")]
        [Tooltip("아이템 간 로컬 간격.\n  X: 열(column) 간격\n  Y: 층(layer) 높이\n  Z: 행(row) 간격")]
        public Vector3 spacing = new(0, 0.3f, 0);
        [Tooltip("한 층에 배치할 열(X축) 수. 1이면 단일 열.")]
        public int columns = 1;
        [Tooltip("한 층에 배치할 행(Z축) 수. 1이면 단일 행.")]
        public int rows = 1;

        [Header("Pool")]
        [Tooltip("ObjectPoolManager 등록 키. Add/MoveTo 타입 검증에도 사용됩니다.")]
        [SerializeField] private string _poolKey = "";

        [Header("Animation")]
        public float addDuration    = 0.15f;  // Add(null) 시 scale-in 시간 (초)
        public float removeDuration = 0.15f;  // Remove 시 scale-out 시간 (초)
        public float flyDuration    = 0.2f;   // Add(item)/MoveTo/Remove(flyTarget) 비행 시간 (초)
        [Tooltip("전달 개수 비례 비행 속도 계수. 0이면 항상 일정 속도.\n" +
                 "실제 비행 시간 = flyDuration / (1 + 개수 × speedScaleCoeff)\n" +
                 "예) 개수=10, 계수=0.2 → 3배속")]
        public float speedScaleCoeff = 0.1f;

        private readonly List<GameObject> _stack = new();
        private int _pendingCount = 0;  // 비행 중인 예약 슬롯 수

        public int    StackCount => _stack.Count;
        public string PoolKey    => _poolKey;  // 외부에서 pool Get() 호출 시 참조

        // ─────────────────────────────────────────
        // 공개 API
        // ─────────────────────────────────────────

        /// <summary>
        /// 맨 위 아이템을 스택에서 제거합니다.
        /// flyTarget 있음 → 해당 위치로 비행 후 풀 반환.
        /// flyTarget 없음 → scale → 0 후 풀 반환.
        /// </summary>
        public void Remove(Transform flyTarget = null, Action onComplete = null)
        {
            if (_stack.Count == 0) { onComplete?.Invoke(); return; }

            int countBeforeRemoval = _stack.Count;
            int top = countBeforeRemoval - 1;
            var item = _stack[top];
            _stack.RemoveAt(top);

            if (item == null) { onComplete?.Invoke(); return; }

            // 부모에서 분리해 월드 공간에서 이동
            item.transform.SetParent(null, worldPositionStays: true);

            if (flyTarget != null)
            {
                // 목표 위치로 비행 후 풀 반환
                float dur = GetScaledFlyDuration(countBeforeRemoval);
                item.transform.DOMove(flyTarget.position, dur)
                    .SetEase(Ease.Linear)
                    .OnComplete(() => { ReturnToPool(item); onComplete?.Invoke(); });
            }
            else
            {
                // scale → 0 후 풀 반환
                item.transform.DOScale(Vector3.zero, removeDuration)
                    .SetEase(Ease.InBack)
                    .OnComplete(() => { ReturnToPool(item); onComplete?.Invoke(); });
            }
        }

        /// <summary>
        /// 아이템을 이 스택에 추가합니다.
        /// item == null → 풀에서 생성 후 scale 0 → 원래 크기 애니메이션.
        /// item != null → 현재 위치에서 슬롯으로 직선 비행 후 punch 애니메이션.
        /// </summary>
        public void Add(GameObject item = null, Action onComplete = null, float flyDurationOverride = -1f)
        {
            if (item == null)
            {
                // 풀에서 생성 후 scale-in
                item = ObjectPoolManager.Instance?.Get(_poolKey, transform.position, Quaternion.identity);
                if (item == null) { onComplete?.Invoke(); return; }

                var scale = GetCompensatedScale();
                item.transform.SetParent(transform, worldPositionStays: false);
                item.transform.localPosition = SlotLocalPosition(_stack.Count);
                item.transform.localRotation = Quaternion.identity;
                item.transform.localScale    = Vector3.zero;
                _stack.Add(item);

                item.transform.DOScale(scale, addDuration)
                    .OnComplete(() =>
                    {
                        item?.transform.DOPunchScale(scale * 0.3f, 0.25f, 5, 0.5f)
                                .OnComplete(() => onComplete?.Invoke());
                    });
            }
            else
            {
                // 기존 아이템을 현재 위치에서 슬롯으로 비행
                // flyDurationOverride > 0: 보내는 쪽(source)이 계산한 시간 사용
                // 그 외: 이 스택 자체의 계수로 계산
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

                        onComplete?.Invoke();  // 착지 즉시 호출 → 인벤토리 동기화가 PunchScale 이전에 완료되도록
                        item.transform.DOPunchScale(scale * 0.3f, 0.25f, 5, 0.5f);
                    });
            }
        }

        /// <summary>
        /// 맨 위 아이템을 target 스택으로 이동합니다.
        /// itemType이 다르거나 스택이 비어 있으면 false를 반환합니다.
        /// </summary>
        public bool MoveTo(ItemStackDisplay target, Action onArrival = null)
        {
            if (target == null || target == this)   return false;
            if (_poolKey != target._poolKey)        return false;
            if (_stack.Count == 0)                  return false;

            // 보내기 시작 시점의 소스 개수와 소스 계수로 비행 시간 결정
            float dur = GetScaledFlyDuration(_stack.Count);

            int top  = _stack.Count - 1;
            var item = _stack[top];
            _stack.RemoveAt(top);
            if (item == null) return false;

            // 부모에서 분리 후 기존 DOTween 제거 → target.Add() 에 위임 (비행 + 착지 애니메이션 포함)
            item.transform.SetParent(null, worldPositionStays: true);
            item.transform.DOKill();  // Add(null) 등의 진행 중인 애니메이션 제거 (이중 PunchScale 방지)
            target.Add(item, onComplete: onArrival, flyDurationOverride: dur);
            return true;
        }

        // ─────────────────────────────────────────
        // 내부 유틸리티
        // ─────────────────────────────────────────

        /// <summary>현재 스택 개수와 speedScaleCoeff를 기반으로 baseDuration을 가속합니다.
        /// 코루틴의 WaitForSeconds 인자로 사용하세요.</summary>
        public float GetScaledDuration(float baseDuration)
            => speedScaleCoeff > 0f ? baseDuration / (1f + _stack.Count * speedScaleCoeff) : baseDuration;

        private float GetScaledFlyDuration(int count)
            => speedScaleCoeff > 0f ? flyDuration / (1f + count * speedScaleCoeff) : flyDuration;

        /// <summary>슬롯 인덱스를 로컬 좌표로 변환합니다. 그리드 설정에 따라 XZ 방향으로 확장됩니다.</summary>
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
