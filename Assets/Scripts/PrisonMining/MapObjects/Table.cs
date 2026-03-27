using System.Collections;
using UnityEngine;
using PrisonMining;
using PrisonMining.Core;
using PrisonMining.MapObjects;
using PrisonMining.Player;

/// <summary>
/// 수갑 → 돈 변환 테이블.
/// InteractableZone 진입 시 백팩의 수갑 비주얼을 꺼내 수갑 스택으로 이동시킵니다.
/// </summary>
public class Table : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InteractableZone _zone;           // 플레이어 감지 존
    [SerializeField] private ItemStackDisplay _handcuffStack;  // 수갑을 전달받을 스택
    [SerializeField] private PrisonerReception _prisonerReception;  // 수갑 배달할 접수처

    [Header("Money")]
    [SerializeField] private ItemStackDisplay _moneyStack;   // 돈을 쌓을 스택
    [SerializeField] private TriggerProxy     _pickupZone;   // 돈 픽업 존
    public int   moneyPerHandcuff  = 10;   // 수갑 1개당 돈
    public float pickupInterval    = 0.1f; // 돈 픽업 주기 (초)

    [Header("Conversion")]
    public float conversionInterval = 0.3f;  // 수갑 소비 주기 (초)

    private Coroutine _conversionCoroutine;
    private Coroutine _deliveryCoroutine;
    private Coroutine _pickupCoroutine;
    private bool      _isPlayerInside;
    private bool      _isPlayerInPickupZone;

    private void Update()
    {
        // PoliceWorker가 수갑을 추가했을 때 플레이어 진입 없이도 배달 시작
        if (_deliveryCoroutine == null &&
            _handcuffStack != null && _handcuffStack.StackCount > 0 &&
            _prisonerReception != null && _prisonerReception.CurrentPrisoner != null &&
            _prisonerReception.CurrentPrisoner.HasReachedTarget())
        {
            _deliveryCoroutine = StartCoroutine(DeliveryRoutine());
        }
    }

    private void OnEnable()
    {
        if (_zone != null) { _zone.OnEnter += HandleEnter; _zone.OnExit += HandleExit; }
        if (_prisonerReception != null)
        {
            _prisonerReception.OnPrisonerReady    += HandlePrisonerReady;
            _prisonerReception.OnPrisonerFulfilled += HandlePrisonerFulfilled;
        }
        if (_pickupZone != null) { _pickupZone.OnEnter += HandlePickupEnter; _pickupZone.OnExit += HandlePickupExit; }
    }

    private void OnDisable()
    {
        if (_zone != null) { _zone.OnEnter -= HandleEnter; _zone.OnExit -= HandleExit; }
        if (_prisonerReception != null)
        {
            _prisonerReception.OnPrisonerReady    -= HandlePrisonerReady;
            _prisonerReception.OnPrisonerFulfilled -= HandlePrisonerFulfilled;
        }
        if (_pickupZone != null) { _pickupZone.OnEnter -= HandlePickupEnter; _pickupZone.OnExit -= HandlePickupExit; }
        _isPlayerInside = false;
        _isPlayerInPickupZone = false;
        StopConversionCoroutine();
        StopPickupCoroutine();
    }

    // ─── 플레이어 진입: 변환 코루틴 시작 ───
    private void HandleEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        _isPlayerInside = true;
        if (_conversionCoroutine == null)
            _conversionCoroutine = StartCoroutine(ConversionRoutine());
    }

    // ─── 플레이어 이탈: 변환 코루틴 중단 ───
    private void HandleExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        _isPlayerInside = false;
        StopConversionCoroutine();
    }

    // ─── 플레이어 체류 중 주기적으로 수갑 1개 이동 ───
    private IEnumerator ConversionRoutine()
    {
        while (_isPlayerInside)
        {
            if (!TryMoveHandcuff()) break;
            // 수갑이 추가됐을 때 대기 죄수가 있으면 배달 시작
            if (_deliveryCoroutine == null &&
                _prisonerReception?.CurrentPrisoner != null &&
                _prisonerReception.CurrentPrisoner.HasReachedTarget())
            {
                _deliveryCoroutine = StartCoroutine(DeliveryRoutine());
            }
            var playerCtrl = PlayerController.Instance;
            var backpack = playerCtrl != null ? playerCtrl.GetComponent<BackpackDisplay>() : null;
            var handcuffStack = backpack != null ? backpack.HandcuffStack : null;
            float wait = handcuffStack != null ? handcuffStack.GetScaledDuration(conversionInterval) : conversionInterval;
            yield return new WaitForSeconds(wait);
        }
        _conversionCoroutine = null;
    }

    // ─── 인벤토리 소비 후 백팩 수갑 비주얼을 스택으로 이동 ───
    private bool TryMoveHandcuff()
    {
        var inv = PlayerInventory.Instance;
        if (inv == null || inv.Handcuffs < 1) return false;

        var backpack = PlayerController.Instance?.GetComponent<BackpackDisplay>();
        if (backpack?.HandcuffStack != null && backpack.HandcuffStack.StackCount > 0)
        {
            // 비주얼 먼저 이동 → 이후 UseHandcuffs의 SyncStack이 중복 제거하지 않도록 순서 보장
            backpack.HandcuffStack.MoveTo(_handcuffStack,
                onArrival: () => SoundManager.Instance?.PlayEscalated("Pop1"));
            inv.UseHandcuffs(1);
        }
        else
        {
            inv.UseHandcuffs(1);
            _handcuffStack?.Add();
        }

        return true;
    }

    // ─── 죄수가 데스크에 도달하면 배달 루틴 시작 ───
    private void HandlePrisonerReady()
    {
        if (_deliveryCoroutine == null &&
            _handcuffStack != null && _handcuffStack.StackCount > 0)
        {
            _deliveryCoroutine = StartCoroutine(DeliveryRoutine());
        }
    }

    // ─── 수갑 스택 → 대기 죄수에게 1개씩 배달 ───
    private IEnumerator DeliveryRoutine()
    {
        while (_handcuffStack != null && _handcuffStack.StackCount > 0 &&
               _prisonerReception?.CurrentPrisoner != null &&
               _prisonerReception.CurrentPrisoner.HasReachedTarget())
        {
            var prisoner = _prisonerReception.CurrentPrisoner;
            bool done = false;

            // 죄수 위치로 비행 후 수갑 카운트 감소
            _handcuffStack.Remove(
                flyTarget:  prisoner.transform,
                onComplete: () =>
                {
                    SoundManager.Instance?.PlayOneShot("Pop3");
                    prisoner.DecreaseRequiredHandcuffs(1);
                    done = true;
                });

            yield return new WaitUntil(() => done || prisoner == null);
            yield return new WaitForSeconds(_handcuffStack.GetScaledDuration(_handcuffStack.flyDuration));
        }

        _deliveryCoroutine = null;
    }

    private void StopConversionCoroutine()
    {
        if (_conversionCoroutine == null) return;
        StopCoroutine(_conversionCoroutine);
        _conversionCoroutine = null;
    }

    // ─── 죄수 수속 완료 → 돈 스택에 추가 (메시 1개 = 돈 1이므로 moneyPerHandcuff 배수로 추가) ───
    private void HandlePrisonerFulfilled(int totalHandcuffs)
    {
        if (_moneyStack == null) return;
        SoundManager.Instance?.PlayOneShot("Pop_Double");
        int totalMoney = totalHandcuffs * moneyPerHandcuff;
        for (int i = 0; i < totalMoney; i++)
            _moneyStack.Add();
    }

    // ─── 픽업 존 진입/이탈 ───
    private void HandlePickupEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        _isPlayerInPickupZone = true;
        _pickupCoroutine ??= StartCoroutine(MoneyPickupRoutine());
    }

    private void HandlePickupExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        _isPlayerInPickupZone = false;
        StopPickupCoroutine();
    }

    // ─── 돈 스택에서 1개씩 플레이어 인벤토리로 이동 ───
    private IEnumerator MoneyPickupRoutine()
    {
        bool _cashSoundPlayed = false;
        while (_isPlayerInPickupZone)
        {
            if (_moneyStack == null || _moneyStack.StackCount <= 0) break;

            if (!_cashSoundPlayed)
            {
                SoundManager.Instance?.PlayOneShot("Cash");
                _cashSoundPlayed = true;
            }
            var inv = PlayerInventory.Instance;
            if (inv == null) break;

            var player     = PlayerController.Instance;
            var backpack   = player != null ? player.GetComponent<BackpackDisplay>() : null;
            var moneyStack = backpack != null ? backpack.MoneyStack : null;

            if (moneyStack != null)
            {
                // MoveTo: 비주얼 먼저 이동(스택 TOP 위치로) → 착지 후 인벤토리 반영 → SyncStack delta=0 보장
                _moneyStack.MoveTo(moneyStack, onArrival: () => inv.AddMoney(1));
            }
            else
            {
                var flyTarget = player != null ? player.transform : null;
                _moneyStack.Remove(flyTarget: flyTarget, onComplete: () => inv.AddMoney(1));
            }

            yield return new WaitForSeconds(_moneyStack.GetScaledDuration(pickupInterval));
        }
        _pickupCoroutine = null;
    }

    private void StopPickupCoroutine()
    {
        if (_pickupCoroutine == null) return;
        StopCoroutine(_pickupCoroutine);
        _pickupCoroutine = null;
    }
}
