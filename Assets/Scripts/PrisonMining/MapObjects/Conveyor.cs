using System;
using DG.Tweening;
using PrisonMining.Core;
using UnityEngine;

/// <summary>
/// 컨베이어 벨트 애니메이션 컴포넌트.
/// Machine이 소유하며, Run() 호출 시 start → end로 아이템을 이동시키고
/// 완료되면 OnDelivered 이벤트를 발생시킵니다.
/// </summary>
public class Conveyor : MonoBehaviour
{
    [Header("Path")]
    public Transform start;        // 아이템 생성 위치
    public Transform end;          // 아이템 소멸 위치

    [Header("Timing")]
    public float duration = 4f;   // start → end 이동 시간 (초)
    public float delay    = 1.5f; // 배달 시작부터 다음 실행까지 대기 (초)

    [Header("Pool")]
    [SerializeField] private string _poolKey = "Handcuff"; // 이동할 아이템 풀 키

    /// <summary>아이템이 end에 도달했을 때 발생합니다.</summary>
    public event Action OnDelivered;

    /// <summary>컨베이어 애니메이션을 1회 실행합니다 (동시 다중 실행 가능).</summary>
    public void Run()
    {
        if (start == null || end == null) { OnDelivered?.Invoke(); return; }

        var obj = ObjectPoolManager.Instance?.Get(_poolKey, start.position, Quaternion.identity);
        if (obj == null) { OnDelivered?.Invoke(); return; }

        // start → end 직선 이동; 동시 여러 개 실행 가능 (대기 없음)
        obj.transform.DOMove(end.position, duration)
            .SetEase(Ease.Linear)
            .OnComplete(() =>
            {
                OnDelivered?.Invoke();
                obj.transform.DOScale(Vector3.zero, 0.1f)
                    .SetEase(Ease.InBack)
                    .OnComplete(() => ObjectPoolManager.Instance?.Return(obj));
            });
    }
}
