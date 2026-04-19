using System.Collections;
using UnityEngine;
using PrisonMining;
using PrisonMining.Core;
using PrisonMining.MapObjects;
using PrisonMining.Network;
using PrisonMining.Player;

/// <summary>
/// 광물 → 수갑 변환 기계 (네트워크 호환).
///
/// [학습 포인트]
/// 트리거 이벤트는 서버에서만 의미있게 처리. 존에 들어온 Collider로부터 실제로
/// 진입한 플레이어를 역추적해 "그 플레이어의 인벤토리"를 사용합니다.
/// (기존 PlayerInventory.Instance는 로컬 오너만 가리키므로 멀티플레이에서 오작동)
/// </summary>
public class Machine : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InteractableZone _zone;
    [SerializeField] private TriggerProxy _pickupZone;
    [SerializeField] private ItemStackDisplay _oreStack;
    [SerializeField] private ItemStackDisplay _handcuffStack;
    [SerializeField] private Conveyor         _conveyor;

    [Header("Conversion")]
    public float conversionInterval = 0.3f;

    [Header("Pickup")]
    public float pickupInterval = 0.3f;

    private Coroutine _conversionCoroutine;
    private Coroutine _processingCoroutine;
    private Coroutine _pickupCoroutine;

    // 현재 존에 들어와 있는 플레이어 (null이면 비어있음)
    private PlayerController _playerInConversion;
    private PlayerController _playerInPickup;

    private void OnEnable()
    {
        if (_zone != null)        { _zone.OnEnter       += HandleConversionEnter; _zone.OnExit       += HandleConversionExit; }
        if (_pickupZone != null)  { _pickupZone.OnEnter += HandlePickupEnter;     _pickupZone.OnExit += HandlePickupExit; }
        if (_conveyor != null)      _conveyor.OnDelivered += OnConveyorDelivered;
    }

    private void OnDisable()
    {
        if (_zone != null)        { _zone.OnEnter       -= HandleConversionEnter; _zone.OnExit       -= HandleConversionExit; }
        if (_pickupZone != null)  { _pickupZone.OnEnter -= HandlePickupEnter;     _pickupZone.OnExit -= HandlePickupExit; }
        if (_conveyor != null)      _conveyor.OnDelivered -= OnConveyorDelivered;
        _playerInConversion = _playerInPickup = null;
        StopConversionCoroutine();
        StopPickupCoroutine();
    }

    private void Update()
    {
        if (!NetAuthority.IsServerOrOffline) return;
        if (_processingCoroutine == null && _oreStack != null && _oreStack.StackCount > 0)
            _processingCoroutine = StartCoroutine(ProcessingRoutine());
    }

    private void HandleConversionEnter(Collider other)
    {
        if (!NetAuthority.IsServerOrOffline) return;
        if (!other.CompareTag("Player")) return;
        _playerInConversion = other.GetComponentInParent<PlayerController>();
        if (_playerInConversion != null && _conversionCoroutine == null)
            _conversionCoroutine = StartCoroutine(ConversionRoutine());
    }

    private void HandleConversionExit(Collider other)
    {
        if (!NetAuthority.IsServerOrOffline) return;
        if (!other.CompareTag("Player")) return;
        var p = other.GetComponentInParent<PlayerController>();
        if (p != null && p == _playerInConversion)
        {
            _playerInConversion = null;
            StopConversionCoroutine();
        }
    }

    private void HandlePickupEnter(Collider other)
    {
        if (!NetAuthority.IsServerOrOffline) return;
        if (!other.CompareTag("Player")) return;
        _playerInPickup = other.GetComponentInParent<PlayerController>();
        if (_playerInPickup != null && _pickupCoroutine == null)
            _pickupCoroutine = StartCoroutine(PickupRoutine());
    }

    private void HandlePickupExit(Collider other)
    {
        if (!NetAuthority.IsServerOrOffline) return;
        if (!other.CompareTag("Player")) return;
        var p = other.GetComponentInParent<PlayerController>();
        if (p != null && p == _playerInPickup)
        {
            _playerInPickup = null;
            StopPickupCoroutine();
        }
    }

    private IEnumerator ConversionRoutine()
    {
        while (_playerInConversion != null)
        {
            if (!TryConsumeOre(_playerInConversion)) break;
            var oreStack = _playerInConversion.GetComponent<BackpackDisplay>()?.OreStack;
            float wait = oreStack != null ? oreStack.GetScaledDuration(conversionInterval) : conversionInterval;
            yield return new WaitForSeconds(wait);
        }
        _conversionCoroutine = null;
    }

    private bool TryConsumeOre(PlayerController player)
    {
        if (player == null) return false;
        var inv = player.GetComponent<PlayerInventory>();
        if (inv == null || inv.Ores < 1) return false;

        void onLanded()
        {
            SoundManager.Instance?.PlayEscalated("Pop1");
            if (_processingCoroutine == null)
                _processingCoroutine = StartCoroutine(ProcessingRoutine());
        }

        var backpack = player.GetComponent<BackpackDisplay>();
        if (backpack?.OreStack != null && backpack.OreStack.StackCount > 0)
        {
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

    private void OnConveyorDelivered()
    {
        if (!NetAuthority.IsServerOrOffline) return;
        _handcuffStack?.Add();

        if (_playerInPickup != null && _pickupCoroutine == null)
            _pickupCoroutine = StartCoroutine(PickupRoutine());
    }

    private IEnumerator ProcessingRoutine()
    {
        while (_oreStack != null && _oreStack.StackCount > 0)
        {
            _oreStack.Remove();
            SoundManager.Instance?.PlayPitched("MachineClank", 2f);

            if (_conveyor != null)
            {
                _conveyor.Run();
                yield return new WaitForSeconds(_conveyor.delay);
            }
            else
            {
                _handcuffStack?.Add();
            }
        }
        _processingCoroutine = null;
    }

    private IEnumerator PickupRoutine()
    {
        while (_playerInPickup != null && _handcuffStack != null && _handcuffStack.StackCount > 0)
        {
            var target = _playerInPickup.GetComponent<BackpackDisplay>()?.HandcuffStack;
            var inv    = _playerInPickup.GetComponent<PlayerInventory>();
            _handcuffStack.MoveTo(target, onArrival: () =>
            {
                inv?.AddHandcuffs(1);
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
