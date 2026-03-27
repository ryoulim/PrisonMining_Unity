using System.Collections;
using UnityEngine;
using DG.Tweening;
using PrisonMining.MapObjects;
using PrisonMining.Player;
using PrisonMining.UI;

namespace PrisonMining.Core
{
    /// <summary>
    /// 구매 존(PurchaseZone) 해금 순서를 관리합니다.
    ///
    /// 조건:
    ///   - 20원 최초 획득    → 1번 발판 해제
    ///   - 1번 발판 구매 후 사라짐 → 2, 3번 발판 해제
    ///   - 2번 또는 3번 구매 후 사라짐 → 4번 발판 해제
    /// </summary>
    public class ZoneProgressionManager : MonoBehaviour
    {
        [Header("Zones")]
        [SerializeField] private PurchaseZone zone1;
        [SerializeField] private PurchaseZone zone2;
        [SerializeField] private PurchaseZone zone3;
        [SerializeField] private PurchaseZone zone4;

        [Header("Settings")]
        [Tooltip("1번 발판이 해제되는 최소 보유 금액")]
        public long zone1MoneyThreshold = 20;

        [Header("Zone1 카메라 컷신")]
        [Tooltip("카메라가 바라볼 발판 위치 (미설정 시 zone1.transform 사용)")]
        [SerializeField] private Transform _zone1CameraLookAt;
        [Tooltip("카메라 이동 시간 (초)")]
        [SerializeField] private float _cutsceneCameraMoveDuration = 0.8f;
        [Tooltip("카메라 도착 후 대기 시간 (초)")]
        [SerializeField] private float _cutsceneHoldDuration = 1.2f;
        [Tooltip("카메라 복귀 이동 시간 (초)")]
        [SerializeField] private float _cutsceneReturnDuration = 0.6f;
        [Tooltip("Zone1 팝인 애니메이션 시간 (초)")]
        [SerializeField] private float _zone1ActivateDuration = 0.4f;

        private bool _zone1Unlocked;

        private void OnEnable()
        {
            var inv = PlayerInventory.Instance;
            if (inv != null) inv.OnInventoryChanged += CheckZone1Unlock;

            if (zone1 != null) zone1.OnDisappeared += OnZone1Disappeared;
            if (zone2 != null) zone2.OnDisappeared += OnZone2Or3Disappeared;
            if (zone3 != null) zone3.OnDisappeared += OnZone2Or3Disappeared;
        }

        private void OnDisable()
        {
            var inv = PlayerInventory.Instance;
            if (inv != null) inv.OnInventoryChanged -= CheckZone1Unlock;

            if (zone1 != null) zone1.OnDisappeared -= OnZone1Disappeared;
            if (zone2 != null) zone2.OnDisappeared -= OnZone2Or3Disappeared;
            if (zone3 != null) zone3.OnDisappeared -= OnZone2Or3Disappeared;
        }

        private void Start()
        {
            var inv = PlayerInventory.Instance;
            if (inv != null) inv.OnInventoryChanged += CheckZone1Unlock;

            CheckZone1Unlock();
        }

        private void CheckZone1Unlock()
        {
            if (_zone1Unlocked) return;
            var inv = PlayerInventory.Instance;
            if (inv == null || inv.Money < zone1MoneyThreshold) return;

            _zone1Unlocked = true;
            Unlock(zone1);
            StartCoroutine(Zone1CutsceneRoutine());
        }

        private IEnumerator Zone1CutsceneRoutine()
        {
            // zone1이 없거나 카메라 기준점도 없으면 컷신 스킵
            Transform lookAt = _zone1CameraLookAt != null
                ? _zone1CameraLookAt
                : (zone1 != null ? zone1.transform : null);
            if (lookAt == null) yield break;

            // zone1을 scale=0으로 숨긴 채 대기 (애니메이션은 카메라 도착 후 재생)
            Vector3 zone1OriginalScale = zone1 != null ? zone1.transform.localScale : Vector3.one;
            if (zone1 != null)
                zone1.transform.localScale = Vector3.zero;

            // 1. 조이스틱 잠금 + 카메라 언팔로우 후 발판 위치로 이동
            VirtualJoystick.Instance?.SetLocked(true);

            var cam = Camera.main;
            CameraFollow follow = null;
            if (cam != null)
            {
                follow = cam.GetComponent<CameraFollow>();
                if (follow != null) follow.enabled = false;

                float heightDif    = cam.transform.position.y - lookAt.position.y;
                float requiredDist = heightDif / -cam.transform.forward.y;
                Vector3 targetPos  = lookAt.position - cam.transform.forward * requiredDist;
                targetPos.y        = cam.transform.position.y;

                cam.transform.DOMove(targetPos, _cutsceneCameraMoveDuration).SetEase(Ease.OutCubic);
                yield return new WaitForSeconds(_cutsceneCameraMoveDuration);
            }

            // 2. 카메라 도착 후 팝인 애니메이션 재생 + 완료까지 대기
            if (zone1 != null)
            {
                bool animDone = false;
                zone1.transform.DOScale(zone1OriginalScale, _zone1ActivateDuration)
                    .SetEase(Ease.OutBack)
                    .OnComplete(() => animDone = true);
                yield return new WaitUntil(() => animDone);
            }

            // 3. 짧은 감상 대기
            yield return new WaitForSeconds(_cutsceneHoldDuration);

            // 4. 카메라 플레이어 위치로 복귀 후 팔로우 재활성화
            if (cam != null)
            {
                var player = PlayerController.Instance;
                if (player != null)
                {
                    float heightDif    = cam.transform.position.y - player.transform.position.y;
                    float requiredDist = heightDif / -cam.transform.forward.y;
                    Vector3 returnPos  = player.transform.position - cam.transform.forward * requiredDist;
                    returnPos.y        = cam.transform.position.y;

                    var capturedFollow = follow;
                    cam.transform.DOMove(returnPos, _cutsceneReturnDuration).SetEase(Ease.OutCubic)
                        .OnComplete(() =>
                        {
                            if (capturedFollow != null) capturedFollow.enabled = true;
                        });
                    yield return new WaitForSeconds(_cutsceneReturnDuration);
                }
                else if (follow != null)
                {
                    follow.enabled = true;
                }
            }

            // 조이스틱 해제
            VirtualJoystick.Instance?.SetLocked(false);
        }

        private void OnZone1Disappeared()
        {
            Unlock(zone2);
            Unlock(zone3);
        }

        private void OnZone2Or3Disappeared()
        {
            Unlock(zone4);
        }

        private static void Unlock(PurchaseZone zone)
        {
            if (zone != null) zone.gameObject.SetActive(true);
        }
    }
}
