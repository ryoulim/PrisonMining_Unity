using System;
using DG.Tweening;
using PrisonMining.Core;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// 컨베이어 벨트 애니메이션 (네트워크 동기화).
///
/// [학습 포인트 — 비주얼 브로드캐스트 ClientRpc]
/// 서버 Machine이 Run()을 호출하면 → 서버가 PlayBeltClientRpc로 모든 클라에게 애니메이션 지시.
/// 각 클라는 로컬에서 DOTween으로 start→end 이동 재생 (풀에서 수갑 오브젝트 꺼내 flying).
/// OnDelivered 콜백은 서버에서만 발화 (Machine이 그 시점에 수갑 스택에 Add()를 수행).
/// </summary>
public class Conveyor : NetworkBehaviour
{
    [Header("Path")]
    public Transform start;
    public Transform end;

    [Header("Timing")]
    public float duration = 4f;
    public float delay    = 1.5f;

    [Header("Pool")]
    [SerializeField] private string _poolKey = "Handcuff";

    /// <summary>서버에서만 발화 (DOTween OnComplete → 서버 타이밍 기준).</summary>
    public event Action OnDelivered;

    /// <summary>서버에서 호출. 모든 클라에 벨트 애니메이션 브로드캐스트 + 서버 도착 이벤트 스케줄.</summary>
    public void Run()
    {
        if (!IsServer && IsSpawned) return;  // 서버 권위 호출만 허용
        if (start == null || end == null) { OnDelivered?.Invoke(); return; }

        PlayBeltClientRpc();
        // 서버는 duration 후에 OnDelivered 호출 (정확한 타이밍)
        DOVirtual.DelayedCall(duration, () => OnDelivered?.Invoke()).SetId(this);
    }

    [ClientRpc]
    private void PlayBeltClientRpc()
    {
        PlayBeltLocal();
    }

    private void PlayBeltLocal()
    {
        if (start == null || end == null) return;
        var obj = ObjectPoolManager.Instance?.Get(_poolKey, start.position, Quaternion.identity);
        if (obj == null) return;

        obj.transform.DOMove(end.position, duration)
            .SetEase(Ease.Linear)
            .OnComplete(() =>
            {
                obj.transform.DOScale(Vector3.zero, 0.1f)
                    .SetEase(Ease.InBack)
                    .OnComplete(() => ObjectPoolManager.Instance?.Return(obj));
            });
    }
}
