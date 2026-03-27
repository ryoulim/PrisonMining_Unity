using System;
using UnityEngine;
using PrisonMining.Player;
using PrisonMining.Core;

namespace PrisonMining.UI
{
    /// <summary>
    /// 게임 진행 목표 지점을 3D 화살표로 안내합니다.
    ///
    /// ■ 오프스크린 (목표가 화면 밖)
    ///     플레이어 주변에서 목표 XZ 방향을 가리키는 화살표 (Y 무시)
    ///
    /// ■ 온스크린 (목표가 화면 안)
    ///     목표 위치에서 Y축으로 회전하며 아래를 가리키는 화살표
    ///
    /// ■ 목표 진행
    ///     첫 번째 목표: 플레이어 인벤토리에 광석이 최초 유입된 시점에 활성화
    ///     이후 목표: 플레이어가 트리거 안에 있는 동안 인벤토리에 변화가 생기면 다음 목표로 이동
    ///
    /// ■ 커스텀 화살표
    ///     offScreenArrowPrefab / onScreenArrowPrefab 에 프리팹을 연결하면
    ///     기본 도형 대신 해당 프리팹을 사용합니다.
    ///     오프스크린 프리팹은 로컬 +Z 방향이 "앞"이어야 합니다.
    ///     온스크린 프리팹은 로컬 -Y 방향이 "아래"이어야 합니다.
    /// </summary>
    public class GoalArrowController : MonoBehaviour
    {
        // ──────────────────────────────────────────────────────────────────────
        // 목표 항목 정의
        // ──────────────────────────────────────────────────────────────────────

        [Serializable]
        public class GoalEntry
        {
            [Tooltip("목표 트리거 오브젝트")]
            public TriggerProxy trigger;
            [Tooltip("온스크린 화살표 Y 높이 오프셋 (목표 위치 기준)")]
            public float heightOffset = 2f;
        }

        // ──────────────────────────────────────────────────────────────────────
        // Inspector 설정
        // ──────────────────────────────────────────────────────────────────────

        [Header("목표 지점")]
        [Tooltip("순서대로 안내할 목표 목록. 트리거 안에서 인벤토리가 변하면 다음 목표로 이동합니다.")]
        public GoalEntry[] goals;

        // ─────────────────────────────────────────

        [Header("오프스크린 화살표 (화면 밖)")]
        [Tooltip("커스텀 프리팹. 로컬 +Z 가 '앞'. null 이면 기본 도형으로 자동 생성.")]
        public GameObject offScreenArrowPrefab;

        [Tooltip("플레이어로부터 화살표까지의 반경 거리")]
        public float sideRadius = 1.8f;

        [Tooltip("플레이어 기준 화살표 Y 높이 오프셋")]
        public float sideHeightOffset = 1.2f;

        // ─────────────────────────────────────────

        [Header("온스크린 화살표 (화면 안)")]
        [Tooltip("커스텀 프리팹. 로컬 -Y 가 '아래'. null 이면 기본 도형으로 자동 생성.")]
        public GameObject onScreenArrowPrefab;

        [Tooltip("Y축 회전 속도 (도/초)")]
        public float spinSpeed = 120f;

        [Tooltip("위아래 보빙 진폭 (m)")]
        public float bobAmplitude = 0.2f;

        [Tooltip("보빙 속도")]
        public float bobSpeed = 2.5f;

        // ──────────────────────────────────────────────────────────────────────
        // 내부 상태
        // ──────────────────────────────────────────────────────────────────────

        private int  _goalIndex  = -1;   // -1 = 아직 비활성
        private bool _done;
        private bool _activated;         // 최초 1회 활성화 여부
        private bool _playerInTrigger;   // 현재 목표 트리거 안에 플레이어가 있는지

        private GameObject _offArrow;
        private GameObject _onArrow;
        private Camera     _cam;
        private Transform  _player;
        private float      _bobTimer;

        // ──────────────────────────────────────────────────────────────────────
        // 생명주기
        // ──────────────────────────────────────────────────────────────────────

        private void Start()
        {
            _cam = Camera.main;

            var pc = PlayerController.Instance;
            if (pc != null) _player = pc.transform;

            _offArrow = offScreenArrowPrefab != null
                ? Instantiate(offScreenArrowPrefab)
                : BuildOffScreenArrow();
            _offArrow.SetActive(false);

            _onArrow = onScreenArrowPrefab != null
                ? Instantiate(onScreenArrowPrefab)
                : BuildOnScreenArrow();
            _onArrow.SetActive(false);

            if (PlayerInventory.Instance != null)
                PlayerInventory.Instance.OnInventoryChanged += OnInventoryChanged;
        }

        private void OnDestroy()
        {
            if (PlayerInventory.Instance != null)
                PlayerInventory.Instance.OnInventoryChanged -= OnInventoryChanged;

            UnsubscribeCurrentGoal();
        }

        // ──────────────────────────────────────────────────────────────────────
        // 이벤트 핸들러
        // ──────────────────────────────────────────────────────────────────────

        /// <summary>광석 최초 획득 시 첫 번째 목표 활성화.</summary>
        private void OnInventoryChanged()
        {
            if (_activated) return;
            if (PlayerInventory.Instance == null || PlayerInventory.Instance.Ores <= 0) return;
            _activated = true;
            ActivateGoal(0);
        }

        /// <summary>현재 목표 트리거에 플레이어 진입 → 인벤토리 변화 감시 시작.</summary>
        private void HandleGoalEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            _playerInTrigger = true;
            if (PlayerInventory.Instance != null)
                PlayerInventory.Instance.OnInventoryChanged += HandleInventoryInTrigger;
        }

        /// <summary>플레이어가 트리거 이탈 → 인벤토리 감시 중단.</summary>
        private void HandleGoalExit(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            _playerInTrigger = false;
            if (PlayerInventory.Instance != null)
                PlayerInventory.Instance.OnInventoryChanged -= HandleInventoryInTrigger;
        }

        /// <summary>트리거 안에서 인벤토리 변화 발생 → 다음 목표로 이동.</summary>
        private void HandleInventoryInTrigger()
        {
            // 즉시 구독 해제하여 이번 목표에서 한 번만 발동
            if (PlayerInventory.Instance != null)
                PlayerInventory.Instance.OnInventoryChanged -= HandleInventoryInTrigger;
            ActivateGoal(_goalIndex + 1);
        }

        // ──────────────────────────────────────────────────────────────────────
        // Update
        // ──────────────────────────────────────────────────────────────────────

        private void Update()
        {
            if (_done || _goalIndex < 0) return;
            if (goals == null || _goalIndex >= goals.Length) return;

            // 플레이어 Transform 지연 탐색
            if (_player == null)
            {
                var pc = PlayerController.Instance;
                if (pc != null) _player = pc.transform;
                else return;
            }

            var entry = goals[_goalIndex];
            if (entry == null || entry.trigger == null) { ActivateGoal(_goalIndex + 1); return; }

            // 화면 내/외 판정
            Vector3 goalPos = entry.trigger.transform.position;
            bool onScreen = IsOnScreen(goalPos);
            _offArrow.SetActive(!onScreen);
            _onArrow.SetActive(onScreen);

            if (onScreen) UpdateOnScreenArrow(goalPos, entry.heightOffset);
            else          UpdateOffScreenArrow(goalPos);
        }

        // ──────────────────────────────────────────────────────────────────────
        // 목표 진행
        // ──────────────────────────────────────────────────────────────────────

        private void ActivateGoal(int index)
        {
            UnsubscribeCurrentGoal();

            if (goals == null || index >= goals.Length)
            {
                _done = true;
                if (_offArrow != null) _offArrow.SetActive(false);
                if (_onArrow  != null) _onArrow.SetActive(false);
                return;
            }

            _goalIndex = index;
            _playerInTrigger = false;

            var entry = goals[_goalIndex];
            if (entry?.trigger != null)
            {
                entry.trigger.OnEnter += HandleGoalEnter;
                entry.trigger.OnExit  += HandleGoalExit;
            }
        }

        private void UnsubscribeCurrentGoal()
        {
            if (goals == null || _goalIndex < 0 || _goalIndex >= goals.Length) return;

            var entry = goals[_goalIndex];
            if (entry?.trigger != null)
            {
                entry.trigger.OnEnter -= HandleGoalEnter;
                entry.trigger.OnExit  -= HandleGoalExit;
            }

            // 트리거 안에 있던 중 목표가 교체되면 인벤토리 구독도 정리
            if (_playerInTrigger && PlayerInventory.Instance != null)
                PlayerInventory.Instance.OnInventoryChanged -= HandleInventoryInTrigger;

            _playerInTrigger = false;
        }

        // ──────────────────────────────────────────────────────────────────────
        // 화살표 업데이트 로직
        // ──────────────────────────────────────────────────────────────────────

        private void UpdateOffScreenArrow(Vector3 goalPos)
        {
            var dir = new Vector3(
                goalPos.x - _player.position.x,
                0f,
                goalPos.z - _player.position.z).normalized;

            _offArrow.transform.position = new Vector3(
                _player.position.x + dir.x * sideRadius,
                _player.position.y + sideHeightOffset,
                _player.position.z + dir.z * sideRadius);

            if (dir.sqrMagnitude > 0.001f)
                _offArrow.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        private void UpdateOnScreenArrow(Vector3 goalPos, float heightOffset)
        {
            _bobTimer += Time.deltaTime;
            float bob = Mathf.Sin(_bobTimer * bobSpeed) * bobAmplitude;

            _onArrow.transform.position = goalPos + Vector3.up * (heightOffset + bob);
            _onArrow.transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        }

        // ──────────────────────────────────────────────────────────────────────
        // 유틸리티
        // ──────────────────────────────────────────────────────────────────────

        private bool IsOnScreen(Vector3 worldPos)
        {
            if (_cam == null) return false;
            var vp = _cam.WorldToViewportPoint(worldPos);
            return vp.z > 0f
                && vp.x > 0.05f && vp.x < 0.95f
                && vp.y > 0.05f && vp.y < 0.95f;
        }

        // ──────────────────────────────────────────────────────────────────────
        // 기본 도형 화살표 빌더
        // ──────────────────────────────────────────────────────────────────────

        private static GameObject BuildOffScreenArrow()
        {
            var root  = new GameObject("GoalArrow_OffScreen");
            var color = new Color(1f, 0.88f, 0f);

            AddPrim(PrimitiveType.Cylinder, root.transform,
                pos:   new Vector3(0f, 0f, 0f),
                rot:   Quaternion.Euler(90f, 0f, 0f),
                scale: new Vector3(0.12f, 0.42f, 0.12f),
                color: color);

            AddPrim(PrimitiveType.Cube, root.transform,
                pos:   new Vector3(-0.21f, 0f, 0.26f),
                rot:   Quaternion.Euler(0f, -42f, 0f),
                scale: new Vector3(0.1f, 0.12f, 0.42f),
                color: color);

            AddPrim(PrimitiveType.Cube, root.transform,
                pos:   new Vector3(0.21f, 0f, 0.26f),
                rot:   Quaternion.Euler(0f, 42f, 0f),
                scale: new Vector3(0.1f, 0.12f, 0.42f),
                color: color);

            RemoveColliders(root);
            return root;
        }

        private static GameObject BuildOnScreenArrow()
        {
            var root  = new GameObject("GoalArrow_OnScreen");
            var color = new Color(0.2f, 0.85f, 1f);

            AddPrim(PrimitiveType.Cylinder, root.transform,
                pos:   new Vector3(0f, 0.55f, 0f),
                rot:   Quaternion.identity,
                scale: new Vector3(0.12f, 0.38f, 0.12f),
                color: color);

            AddPrim(PrimitiveType.Cube, root.transform,
                pos:   new Vector3(-0.22f, 0.14f, 0f),
                rot:   Quaternion.Euler(0f, 0f, 42f),
                scale: new Vector3(0.1f, 0.38f, 0.12f),
                color: color);

            AddPrim(PrimitiveType.Cube, root.transform,
                pos:   new Vector3(0.22f, 0.14f, 0f),
                rot:   Quaternion.Euler(0f, 0f, -42f),
                scale: new Vector3(0.1f, 0.38f, 0.12f),
                color: color);

            RemoveColliders(root);
            return root;
        }

        private static void AddPrim(
            PrimitiveType type, Transform parent,
            Vector3 pos, Quaternion rot, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale    = scale;

            var renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                var mat = new Material(renderer.sharedMaterial);
                mat.color = color;
                renderer.material = mat;
            }
        }

        private static void RemoveColliders(GameObject root)
        {
            foreach (var c in root.GetComponentsInChildren<Collider>())
                Destroy(c);
        }
    }
}
