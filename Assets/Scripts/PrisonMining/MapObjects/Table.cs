using System.Collections;
using UnityEngine;
using PrisonMining;
using PrisonMining.Core;
using PrisonMining.MapObjects;
using PrisonMining.Network;
using PrisonMining.Player;

/// <summary>
/// 수갑 → 돈 변환 테이블 (네트워크 호환).
/// Machine과 동일한 원칙: 서버에서만 로직 실행, 진입 Collider에서 실제 플레이어 추출.
/// </summary>
public class Table : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InteractableZone _zone;
    [SerializeField] private ItemStackDisplay _handcuffStack;
    [SerializeField] private PrisonerReception _prisonerReception;

    [Header("Money")]
    [SerializeField] private ItemStackDisplay _moneyStack;
    [SerializeField] private TriggerProxy     _pickupZone;
    public int   moneyPerHandcuff  = 10;
    public float pickupInterval    = 0.1f;

    [Header("Conversion")]
    public float conversionInterval = 0.3f;

    private Coroutine _conversionCoroutine;
    private Coroutine _deliveryCoroutine;
    private Coroutine _pickupCoroutine;

    private PlayerController _playerInsideConversion;
    private PlayerController _playerInPickupZone;

    private void Update()
    {
        if (!NetAuthority.IsServerOrOffline) return;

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
        _playerInsideConversion = null;
        _playerInPickupZone     = null;
        StopConversionCoroutine();
        StopPickupCoroutine();
    }

    private void HandleEnter(Collider other)
    {
        if (!NetAuthority.IsServerOrOffline) return;
        if (!other.CompareTag("Player")) return;
        _playerInsideConversion = other.GetComponentInParent<PlayerController>();
        if (_playerInsideConversion != null && _conversionCoroutine == null)
            _conversionCoroutine = StartCoroutine(ConversionRoutine());
    }

    private void HandleExit(Collider other)
    {
        if (!NetAuthority.IsServerOrOffline) return;
        if (!other.CompareTag("Player")) return;
        var p = other.GetComponentInParent<PlayerController>();
        if (p != null && p == _playerInsideConversion)
        {
            _playerInsideConversion = null;
            StopConversionCoroutine();
        }
    }

    private IEnumerator ConversionRoutine()
    {
        while (_playerInsideConversion != null)
        {
            if (!TryMoveHandcuff(_playerInsideConversion)) break;

            if (_deliveryCoroutine == null &&
                _prisonerReception?.CurrentPrisoner != null &&
                _prisonerReception.CurrentPrisoner.HasReachedTarget())
            {
                _deliveryCoroutine = StartCoroutine(DeliveryRoutine());
            }

            var backpack = _playerInsideConversion.GetComponent<BackpackDisplay>();
            var handcuffStack = backpack != null ? backpack.HandcuffStack : null;
            float wait = handcuffStack != null ? handcuffStack.GetScaledDuration(conversionInterval) : conversionInterval;
            yield return new WaitForSeconds(wait);
        }
        _conversionCoroutine = null;
    }

    private bool TryMoveHandcuff(PlayerController player)
    {
        if (player == null) return false;
        var inv = player.GetComponent<PlayerInventory>();
        if (inv == null || inv.Handcuffs < 1) return false;

        var backpack = player.GetComponent<BackpackDisplay>();
        if (backpack?.HandcuffStack != null && backpack.HandcuffStack.StackCount > 0)
        {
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

    private void HandlePrisonerReady()
    {
        if (!NetAuthority.IsServerOrOffline) return;
        if (_deliveryCoroutine == null &&
            _handcuffStack != null && _handcuffStack.StackCount > 0)
        {
            _deliveryCoroutine = StartCoroutine(DeliveryRoutine());
        }
    }

    private IEnumerator DeliveryRoutine()
    {
        while (_handcuffStack != null && _handcuffStack.StackCount > 0 &&
               _prisonerReception?.CurrentPrisoner != null &&
               _prisonerReception.CurrentPrisoner.HasReachedTarget())
        {
            var prisoner = _prisonerReception.CurrentPrisoner;
            bool done = false;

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

    private void HandlePrisonerFulfilled(int totalHandcuffs)
    {
        if (!NetAuthority.IsServerOrOffline) return;
        if (_moneyStack == null) return;
        SoundManager.Instance?.PlayOneShot("Pop_Double");
        int totalMoney = totalHandcuffs * moneyPerHandcuff;
        for (int i = 0; i < totalMoney; i++)
            _moneyStack.Add();
    }

    private void HandlePickupEnter(Collider other)
    {
        if (!NetAuthority.IsServerOrOffline) return;
        if (!other.CompareTag("Player")) return;
        _playerInPickupZone = other.GetComponentInParent<PlayerController>();
        if (_playerInPickupZone != null) _pickupCoroutine ??= StartCoroutine(MoneyPickupRoutine());
    }

    private void HandlePickupExit(Collider other)
    {
        if (!NetAuthority.IsServerOrOffline) return;
        if (!other.CompareTag("Player")) return;
        var p = other.GetComponentInParent<PlayerController>();
        if (p != null && p == _playerInPickupZone)
        {
            _playerInPickupZone = null;
            StopPickupCoroutine();
        }
    }

    private IEnumerator MoneyPickupRoutine()
    {
        bool _cashSoundPlayed = false;
        while (_playerInPickupZone != null)
        {
            if (_moneyStack == null || _moneyStack.StackCount <= 0) break;

            if (!_cashSoundPlayed)
            {
                SoundManager.Instance?.PlayOneShot("Cash");
                _cashSoundPlayed = true;
            }
            var inv = _playerInPickupZone.GetComponent<PlayerInventory>();
            if (inv == null) break;

            var backpack   = _playerInPickupZone.GetComponent<BackpackDisplay>();
            var moneyStack = backpack != null ? backpack.MoneyStack : null;

            if (moneyStack != null)
            {
                _moneyStack.MoveTo(moneyStack, onArrival: () => inv.AddMoney(1));
            }
            else
            {
                _moneyStack.Remove(flyTarget: _playerInPickupZone.transform, onComplete: () => inv.AddMoney(1));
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
