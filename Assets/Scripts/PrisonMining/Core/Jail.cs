using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using TMPro;
using DG.Tweening;
using PrisonMining;

namespace PrisonMining.Core
{
    /// <summary>
    /// 감옥 루트 오브젝트에 붙이는 관리 컴포넌트 (네트워크 공유).
    ///
    /// [학습 포인트 — 물리 이벤트 + ClientRpc 연출]
    /// ─ TriggerProxy의 OnTriggerEnter/Exit 는 Prisoner(NetworkTransform)가 서버에서
    ///   돌고 있으므로 서버 인스턴스에서만 발화합니다. 따라서 _doorOccupancy 같은
    ///   상태는 서버에서 관리하고, 문 애니메이션은 모든 클라에 보여야 하니 ClientRpc로
    ///   열기/닫기 지시를 브로드캐스트합니다.
    /// ─ 점수 텍스트(UpdateScoreDisplay)는 PrisonManager.OnPrisonDataChanged 이벤트를
    ///   각 클라이언트가 로컬로 받아서 갱신하므로 별도 RPC가 필요 없습니다.
    /// </summary>
    public class Jail : NetworkBehaviour
    {
        /// <summary>GameManager.TheJail 브리지를 통한 접근. 기존 호출부 변경 불필요.</summary>
        public static Jail Instance => GameManager.TheJail;

        [Header("문")]
        [Tooltip("문 앞 BoxCollider+TriggerProxy가 붙은 자식 GO")]
        public TriggerProxy doorZone;
        public JailDoor door;
        [Tooltip("마지막 죄수가 통과한 뒤 문이 닫히기까지 대기 시간 (초)")]
        public float doorCloseDelay = 1.5f;

        [Header("점수")]
        [Tooltip("ScoreCount 하위의 TextMeshPro")]
        public TextMeshPro scoreText;
        [Tooltip("수감 목표 인원")]
        public int targetCount = 10;

        [Header("감옥 확장")]
        [Tooltip("Score 달성 시 활성화할 구매 UI Zone (Canvas_Zone(Prioner))")]
        [SerializeField] private GameObject _upgradeZoneUI;

        [Header("확장 - 카메라")]
        [Tooltip("확장 연출 시 카메라가 중심에 담을 Transform")]
        [SerializeField] private Transform _cameraLookAt;
        [Tooltip("카메라 이동 시간 (초)")]
        [SerializeField] private float _cameraMoveDuration = 0.8f;

        [Header("확장 - 비활성화 오브젝트")]
        [SerializeField] private GameObject[] _objectsToDeactivate;
        [SerializeField] private float _deactivateDuration = 0.35f;

        [Header("확장 - 활성화 오브젝트")]
        [SerializeField] private GameObject[] _objectsToActivate;
        [SerializeField] private float _activateDuration = 0.4f;

        [Header("슬롯 그리드")]
        public Vector3 slotAreaCenter = Vector3.zero;
        public Vector3 slotAreaSize   = new Vector3(6f, 0f, 5f);
        public float   slotSpacing    = 1.2f;

        /// <summary>수감 목표 달성 시 발생하는 게임 종료 이벤트. 서버에서만 발화.</summary>
        public event Action OnGameComplete;

        private int      _doorOccupancy;
        private Coroutine _closeCoroutine;

        private readonly List<Vector3> _slotPositions = new();
        private int _nextSlotIndex;

        // ─────────────────────────────────────────
        // Unity 생명주기
        // ─────────────────────────────────────────

        public override void OnNetworkSpawn()
        {
            BuildSlotGrid();
            UpdateScoreDisplay();

            // 트리거 이벤트는 서버에서만 구독 (서버 물리만 돌림)
            if (IsServer && doorZone != null)
            {
                doorZone.OnEnter += HandleDoorEnter;
                doorZone.OnExit  += HandleDoorExit;
            }

            if (PrisonManager.Instance != null)
                PrisonManager.Instance.OnPrisonDataChanged += OnPrisonDataChanged;
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && doorZone != null)
            {
                doorZone.OnEnter -= HandleDoorEnter;
                doorZone.OnExit  -= HandleDoorExit;
            }

            if (PrisonManager.Instance != null)
                PrisonManager.Instance.OnPrisonDataChanged -= OnPrisonDataChanged;
        }

        // ─────────────────────────────────────────
        // 슬롯 그리드 (서버 권위 인덱스)
        // ─────────────────────────────────────────

        private void BuildSlotGrid()
        {
            _slotPositions.Clear();

            Vector3 worldCenter = transform.TransformPoint(slotAreaCenter);
            int cols = Mathf.Max(1, Mathf.FloorToInt(slotAreaSize.x / slotSpacing));
            int rows = Mathf.Max(1, Mathf.FloorToInt(slotAreaSize.z / slotSpacing));

            float startX = worldCenter.x - (cols - 1) * slotSpacing * 0.5f;
            float startZ = worldCenter.z - (rows - 1) * slotSpacing * 0.5f;

            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    _slotPositions.Add(new Vector3(
                        startX + c * slotSpacing,
                        worldCenter.y,
                        startZ + r * slotSpacing));
        }

        /// <summary>서버에서만 의미 있음. 다음 빈 슬롯 월드 좌표.</summary>
        public Vector3 GetNextSlotPosition()
        {
            if (_slotPositions.Count == 0) BuildSlotGrid();
            if (_nextSlotIndex >= _slotPositions.Count) _nextSlotIndex = 0;
            return _slotPositions[_nextSlotIndex++];
        }

        // ─────────────────────────────────────────
        // 문 트리거 — 서버에서만 동작
        // ─────────────────────────────────────────

        private void HandleDoorEnter(Collider other)
        {
            if (!other.CompareTag("Prisoner")) return;
            _doorOccupancy++;
            if (_closeCoroutine != null) StopCoroutine(_closeCoroutine);
            OpenDoorClientRpc();
        }

        private void HandleDoorExit(Collider other)
        {
            if (!other.CompareTag("Prisoner")) return;
            _doorOccupancy = Mathf.Max(0, _doorOccupancy - 1);
            if (_doorOccupancy == 0)
                _closeCoroutine = StartCoroutine(DelayedClose());
        }

        private IEnumerator DelayedClose()
        {
            yield return new WaitForSeconds(doorCloseDelay);
            CloseDoorClientRpc();
        }

        [ClientRpc] private void OpenDoorClientRpc()  => door?.OpenDoor();
        [ClientRpc] private void CloseDoorClientRpc() => door?.CloseDoor();

        // ─────────────────────────────────────────
        // 점수 / 게임 종료
        // ─────────────────────────────────────────

        private void OnPrisonDataChanged()
        {
            UpdateScoreDisplay();

            // 목표 달성 판정은 서버에서만 신뢰할 수 있음
            if (!IsServer) return;
            if (PrisonManager.Instance != null
                && PrisonManager.Instance.CapturedPrisoners >= targetCount)
            {
                OnGameComplete?.Invoke();
                ShowUpgradeZoneClientRpc();
            }
        }

        [ClientRpc]
        private void ShowUpgradeZoneClientRpc()
        {
            if (_upgradeZoneUI != null)
            {
                Vector3 originalScale = _upgradeZoneUI.transform.localScale;
                _upgradeZoneUI.transform.localScale = Vector3.zero;
                _upgradeZoneUI.SetActive(true);
                _upgradeZoneUI.transform
                    .DOScale(originalScale, 0.4f)
                    .SetEase(Ease.OutBack);
            }
            else if (IsServer)
            {
                GameManager.Instance?.GameOver();   // fallback
            }
        }

        /// <summary>
        /// Canvas_Zone(Prioner)의 PurchaseZone.onPurchaseComplete 에 연결하세요.
        /// PurchaseZone은 이미 서버 권위로 작동하므로 이 메서드도 서버에서만 호출됩니다.
        /// </summary>
        public void StartExpansion()
        {
            if (!IsServer) return;
            ExpansionSequenceClientRpc();
        }

        [ClientRpc]
        private void ExpansionSequenceClientRpc()
        {
            StartCoroutine(ExpansionSequence());
        }

        private IEnumerator ExpansionSequence()
        {
            // 1. CameraFollow 중단 후 LookAt 위치로 이동
            var cam = Camera.main;
            if (cam != null)
            {
                var follow = cam.GetComponent<CameraFollow>();
                if (follow != null) follow.enabled = false;

                if (_cameraLookAt != null)
                {
                    float heightDif      = cam.transform.position.y - _cameraLookAt.position.y;
                    float requiredDist   = heightDif / -cam.transform.forward.y;
                    Vector3 targetPos    = _cameraLookAt.position - cam.transform.forward * requiredDist;
                    targetPos.y          = cam.transform.position.y;

                    cam.transform.DOMove(targetPos, _cameraMoveDuration).SetEase(Ease.OutCubic);
                    yield return new WaitForSeconds(_cameraMoveDuration);
                }
            }

            // 2. 지정 오브젝트 스케일 아웃 → 비활성화
            if (_objectsToDeactivate != null)
            {
                foreach (var obj in _objectsToDeactivate)
                {
                    if (obj == null || !obj.activeSelf) continue;
                    var captured = obj;
                    captured.transform
                        .DOScale(Vector3.zero, _deactivateDuration)
                        .SetEase(Ease.InBack)
                        .OnComplete(() => captured.SetActive(false));
                }
                yield return new WaitForSeconds(_deactivateDuration + 0.05f);
            }

            // 3. 지정 오브젝트 활성화 → 스케일 인
            if (_objectsToActivate != null)
            {
                foreach (var obj in _objectsToActivate)
                {
                    if (obj == null) continue;
                    obj.SetActive(true);
                    obj.transform.localScale = Vector3.zero;
                    obj.transform
                        .DOScale(Vector3.one, _activateDuration)
                        .SetEase(Ease.OutBack);
                }
                yield return new WaitForSeconds(_activateDuration + 0.05f);
            }

            // 4. 0.5초 대기 후 게임 종료 (서버에서만)
            yield return new WaitForSeconds(0.5f);
            if (IsServer) GameManager.Instance?.GameOver();
        }

        private void UpdateScoreDisplay()
        {
            if (scoreText == null) return;
            int current = PrisonManager.Instance != null
                ? PrisonManager.Instance.CapturedPrisoners : 0;
            scoreText.text = $"{current} / {targetCount}";
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Vector3 worldCenter = transform.TransformPoint(slotAreaCenter);
            Gizmos.color = new Color(0f, 1f, 0f, 0.3f);
            Gizmos.DrawCube(worldCenter, new Vector3(slotAreaSize.x, 0.1f, slotAreaSize.z));

            Gizmos.color = Color.green;
            int cols = Mathf.Max(1, Mathf.FloorToInt(slotAreaSize.x / slotSpacing));
            int rows = Mathf.Max(1, Mathf.FloorToInt(slotAreaSize.z / slotSpacing));
            float startX = worldCenter.x - (cols - 1) * slotSpacing * 0.5f;
            float startZ = worldCenter.z - (rows - 1) * slotSpacing * 0.5f;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    Gizmos.DrawWireSphere(
                        new Vector3(startX + c * slotSpacing, worldCenter.y, startZ + r * slotSpacing),
                        0.25f);
        }
#endif
    }
}
