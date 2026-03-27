using System.Collections;
using UnityEngine;
using PrisonMining;
using PrisonMining.Core;
using PrisonMining.MapObjects;
using PrisonMining.Player;

/// <summary>
/// 광물 → 수갑 변환 기계.
/// _zone: 광물 소비 존 / _pickupZone: 수갑 픽업 존
/// </summary>
public class Machine : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InteractableZone _zone;           // 광물 투입 존
    [SerializeField] private TriggerProxy _pickupZone;     // 수갑 픽업 존
    [SerializeField] private ItemStackDisplay _oreStack;       // 광물 시각화 스택
    [SerializeField] private ItemStackDisplay _handcuffStack;  // 수갑 시각화 스택
    [SerializeField] private Conveyor         _conveyor;       // 컨베이어 (null이면 즉시 수갑 추가)

    [Header("Conversion")]
    public float conversionInterval = 0.3f;  // 광물 소비 주기 (초)

    [Header("Pickup")]
    public float pickupInterval = 0.3f;      // 픽업 주기 (초)

    private Coroutine _conversionCoroutine;
    private Coroutine _processingCoroutine;
    private Coroutine _pickupCoroutine;
    private bool _isConversionPlayerInside;
    private bool _isPickupPlayerInside;

    private void OnEnable()
    {
        if (_zone != null)        { _zone.OnEnter       += HandleConversionEnter; _zone.OnExit       += HandleConversionExit; }
        if (_pickupZone != null)  { _pickupZone.OnEnter += HandlePickupEnter;     _pickupZone.OnExit += HandlePickupExit; }
        if (_conveyor != null)      _conveyor.OnDelivered += OnConveyorDelivered; // 배달 완료 구독
    }

    private void OnDisable()
    {
        if (_zone != null)        { _zone.OnEnter       -= HandleConversionEnter; _zone.OnExit       -= HandleConversionExit; }
        if (_pickupZone != null)  { _pickupZone.OnEnter -= HandlePickupEnter;     _pickupZone.OnExit -= HandlePickupExit; }
        if (_conveyor != null)      _conveyor.OnDelivered -= OnConveyorDelivered; // 배달 완료 구독 해제
        _isConversionPlayerInside = _isPickupPlayerInside = false;
        StopConversionCoroutine();
        StopPickupCoroutine();
    }

    private void Update()
    {
        // PrisonerWorkerAI 등 외부에서 oreStack에 광물이 추가됐을 때 자동으로 처리 시작
        if (_processingCoroutine == null && _oreStack != null && _oreStack.StackCount > 0)
            _processingCoroutine = StartCoroutine(ProcessingRoutine());
    }

    // ─── 광물 투입 존 진입/이탈 ───
    private void HandleConversionEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        _isConversionPlayerInside = true;
        if (_conversionCoroutine == null)
            _conversionCoroutine = StartCoroutine(ConversionRoutine());
    }

    private void HandleConversionExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        _isConversionPlayerInside = false;
        StopConversionCoroutine();
    }

    // ─── 수갑 픽업 존 진입/이탈 ───
    private void HandlePickupEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        _isPickupPlayerInside = true;
        if (_pickupCoroutine == null)
            _pickupCoroutine = StartCoroutine(PickupRoutine());
    }

    private void HandlePickupExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        _isPickupPlayerInside = false;
        StopPickupCoroutine();
    }

    // ─── 플레이어 체류 중 주기적으로 광물 1개 소비 ───
    private IEnumerator ConversionRoutine()
    {
        while (_isConversionPlayerInside)
        {
            if (!TryConsumeOre()) break;
            var oreStack = PlayerController.Instance?.GetComponent<BackpackDisplay>()?.OreStack;
            float wait = oreStack != null ? oreStack.GetScaledDuration(conversionInterval) : conversionInterval;
            yield return new WaitForSeconds(wait);
        }
        _conversionCoroutine = null;
    }

    // ─── 인벤토리 광물 1개 소비 후 백팩 OreStack → 기계 스택으로 비행 ───
    private bool TryConsumeOre()
    {
        var inv = PlayerInventory.Instance;
        if (inv == null || inv.Ores < 1) return false;

        void onLanded()
        {
            SoundManager.Instance?.PlayEscalated("Pop1");
            if (_processingCoroutine == null)
                _processingCoroutine = StartCoroutine(ProcessingRoutine());
        }

        var backpack = PlayerController.Instance?.GetComponent<BackpackDisplay>();
        if (backpack?.OreStack != null && backpack.OreStack.StackCount > 0)
        {
            // 비주얼 먼저 이동 → 이후 UseOres의 SyncStack이 중복 제거하지 않도록 순서 보장
            backpack.OreStack.MoveTo(_oreStack, onArrival: onLanded);
            inv.UseOres(1);
        }
        else
        {
            inv.UseOres(1);
            _oreStack?.Add(onComplete: onLanded);
        }

        return true;
    }

    // ─── 배달 완료: 수갑 스택에 추가 ───
    private void OnConveyorDelivered()
    {
        _handcuffStack?.Add(); // 풀에서 수갑 생성해 스택에 추가

        // 플레이어가 이미 존 안에 있는데 루틴이 꺼져있으면 재시작
        if (_isPickupPlayerInside && _pickupCoroutine == null)
            _pickupCoroutine = StartCoroutine(PickupRoutine());
    }

    // ─── 쌓인 광물을 하나씩 제거하고 컨베이어로 수갑 전달 ───
    private IEnumerator ProcessingRoutine()
    {
        while (_oreStack != null && _oreStack.StackCount > 0)
        {
            _oreStack.Remove(); // 광물 scale → 0 후 풀 반환
            SoundManager.Instance?.PlayPitched("MachineClank", 2f);

            if (_conveyor != null)
            {
                _conveyor.Run();                                   // 컨베이어 1회 실행 (동시 다중 가능)
                yield return new WaitForSeconds(_conveyor.delay); // 배달 시작부터 다음 실행까지 대기
            }
            else
            {
                // 컨베이어 미연결 → 즉시 수갑 추가
                _handcuffStack?.Add();
            }
        }
        _processingCoroutine = null;
    }

    // ─── 수갑 스택에서 플레이어 백팩으로 주기적 픽업 ───
    private IEnumerator PickupRoutine()
    {
        while (_isPickupPlayerInside && _handcuffStack != null && _handcuffStack.StackCount > 0)
        {
            var player = PlayerController.Instance;
            if (player == null) break;
            var target = player.GetComponent<BackpackDisplay>()?.HandcuffStack;
            // 수갑을 백팩 HandcuffStack으로 이동, 도착 후 인벤토리 추가
            _handcuffStack.MoveTo(target, onArrival: () =>
            {
                PlayerInventory.Instance?.AddHandcuffs(1);
                SoundManager.Instance?.PlayEscalated("Pop1");
            });
            yield return new WaitForSeconds(_handcuffStack.GetScaledDuration(pickupInterval));
        }
        _pickupCoroutine = null;
    }

    private void StopConversionCoroutine()
    {
        if (_conversionCoroutine == null) return;
        StopCoroutine(_conversionCoroutine);
        _conversionCoroutine = null;
    }

    private void StopPickupCoroutine()
    {
        if (_pickupCoroutine == null) return;
        StopCoroutine(_pickupCoroutine);
        _pickupCoroutine = null;
    }
}
