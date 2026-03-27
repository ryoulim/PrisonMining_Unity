using UnityEngine;
using UnityEngine.Animations.Rigging;
using PrisonMining.Core;
using PrisonMining.MapObjects;

namespace PrisonMining.Player
{
    /// <summary>
    /// 씬 하이어라키에 미리 배치된 도구들을 활성/비활성으로 전환합니다.
    /// Player 하위에 도구 오브젝트들을 배치하고(비활성 상태) tools 배열에 연결하세요.
    /// 인덱스 0이 시작 도구입니다.
    /// </summary>
    public class PlayerToolController : MonoBehaviour
    {
        [Header("도구 목록 (씬에 미리 배치된 오브젝트)")]
        [Tooltip("Player 하위에 비활성 상태로 배치된 도구 오브젝트들. 인덱스 0이 기본 도구.")]
        public GameObject[] tools;

        private int      _currentIndex = -1;
        private Animator _animator;
        private bool     _inMineZone = false;

        private Transform                 _visualModel;
        private Vector3                   _visualModelOriginalLocalPos;
        private RigBuilder                _rigBuilder;
        private RuntimeAnimatorController _defaultController;
        private PlayerArmIK               _armIK;
        private PlayerInventory           _inventory;

        /// <summary>플레이어가 현재 MineZone 안에 있는지 여부.</summary>
        public bool IsInMineZone => _inMineZone;

        /// <summary>현재 활성 도구의 MiningTool 컴포넌트. 없으면 null.</summary>
        public MiningTool CurrentTool
        {
            get
            {
                var go = GetTool(_currentIndex);
                return go != null ? go.GetComponent<MiningTool>() : null;
            }
        }

        private void Start()
        {
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null)
            {
                _visualModel = _animator.transform;
                _visualModelOriginalLocalPos = _visualModel.localPosition;
                _defaultController = _animator.runtimeAnimatorController;
            }
            _rigBuilder = GetComponentInChildren<RigBuilder>();
            _armIK      = GetComponentInChildren<PlayerArmIK>();

            _inventory = GetComponentInParent<PlayerInventory>();
            if (_inventory == null) _inventory = GetComponent<PlayerInventory>();
            if (_inventory == null) _inventory = PlayerInventory.Instance;
            if (_inventory != null) _inventory.OnInventoryChanged += RefreshHandcuffIK;

            // 모든 도구를 초기 비활성화
            if (tools != null)
                foreach (var t in tools)
                    if (t != null) t.SetActive(false);

            if (tools != null && tools.Length > 0)
                SwitchTool(0);
        }

        private void OnDestroy()
        {
            if (_inventory != null) _inventory.OnInventoryChanged -= RefreshHandcuffIK;
        }

        // ─────────────────────────────────────────
        // Public API
        // ─────────────────────────────────────────

        /// <summary>MineZone 진입/이탈 시 호출. 현재 도구의 표시 여부와 IK를 함께 제어합니다.</summary>
        public void SetToolActive(bool active)
        {
            _inMineZone = active;
            var current = GetTool(_currentIndex);
            if (current != null) current.SetActive(_inMineZone);

            // 높이 보정: 진입 시 적용, 이탈 시 원래 위치로 복원
            if (_visualModel != null)
            {
                var tool = CurrentTool;
                if (active && tool != null && tool.playerVisualElevation != 0f)
                {
                    var lp = _visualModel.localPosition;
                    lp.y += tool.playerVisualElevation;
                    _visualModel.localPosition = lp;
                }
                else if (!active)
                {
                    _visualModel.localPosition = _visualModelOriginalLocalPos;
                }
            }

            // MineZone 밖에서는 IK 비활성화, 안에서 useIK 도구면 활성화
            if (_armIK != null)
            {
                var tool = CurrentTool;
                if (active && tool != null && tool.useIK)
                    _armIK.EnableIK(tool.ikTargetLeft, tool.ikTargetRight);
                else
                    _armIK.DisableIK();
            }

            // 루프 사운드: 진입 시 도구 클립 재생, 이탈 시 정지
            var loopTool = CurrentTool;
            if (active && loopTool != null && !string.IsNullOrEmpty(loopTool.loopClipName))
                SoundManager.Instance?.PlayLoop(loopTool.loopClipName);
            else
                SoundManager.Instance?.StopLoop();

            RefreshHandcuffIK();
        }

        /// <summary>지정 인덱스 도구로 전환. 이전 도구는 비활성화됩니다.</summary>
        public void SwitchTool(int index)
        {
            if (tools == null || index < 0 || index >= tools.Length) return;

            // 이전 도구 비활성화 및 플레이어 비주얼 복원
            if (_currentIndex >= 0 && _currentIndex != index)
            {
                var prev = GetTool(_currentIndex);
                if (prev != null) prev.SetActive(false);

                if (_visualModel != null)
                    _visualModel.localPosition = _visualModelOriginalLocalPos;
            }

            _currentIndex = index;
            var tool = CurrentTool;

            // 도구에 따른 광석 최대 보유량 갱신
            if (_inventory != null && tool != null)
                _inventory.SetMaxOres(tool.maxOreCapacity);

            // 새 도구 활성화 (MineZone 안일 때만)
            var next = GetTool(_currentIndex);
            if (next != null) next.SetActive(_inMineZone);

            // 플레이어 비주얼 상승 — MineZone 안에 있을 때만 적용
            if (tool != null && _visualModel != null && tool.playerVisualElevation != 0f && _inMineZone)
            {
                var lp = _visualModel.localPosition;
                lp.y  += tool.playerVisualElevation;
                _visualModel.localPosition = lp;
            }

            // 애니메이터 컨트롤러 교체
            if (_animator != null)
            {
                var nextController = (tool != null && tool.animatorOverride != null)
                    ? tool.animatorOverride
                    : _defaultController;
                if (nextController != null && _animator.runtimeAnimatorController != nextController)
                {
                    if (_rigBuilder != null) _rigBuilder.enabled = false;
                    _animator.runtimeAnimatorController = nextController;
                    if (_rigBuilder != null)
                    {
                        _rigBuilder.enabled = true;
                        _rigBuilder.Build();
                    }
                }
            }

            // IK 활성/비활성 — MineZone 안에 있을 때만 활성화
            if (_armIK != null)
            {
                if (tool != null && tool.useIK && _inMineZone)
                    _armIK.EnableIK(tool.ikTargetLeft, tool.ikTargetRight);
                else
                    _armIK.DisableIK();
            }

            // 루프 사운드 갱신 — MineZone 안에서 도구가 교체될 때
            if (_inMineZone && tool != null && !string.IsNullOrEmpty(tool.loopClipName))
                SoundManager.Instance?.PlayLoop(tool.loopClipName);
            else if (_inMineZone)
                SoundManager.Instance?.StopLoop();

            RefreshHandcuffIK();
        }

        // ─────────────────────────────────────────
        // 업그레이드 — PurchaseZone.onPurchaseComplete에 드래그 연결
        // ─────────────────────────────────────────

        /// <summary>드릴로 업그레이드 (tools[1]).</summary>
        public void UpgradeToDrill() => SwitchTool(1);

        /// <summary>중장비로 업그레이드 (tools[2]).</summary>
        public void UpgradeToHeavyEquipment() => SwitchTool(2);

        // ─────────────────────────────────────────

        /// <summary>
        /// 인벤토리 수갑 수에 따라 IK 소스를 전환합니다.
        /// 수갑 있음 → 수갑 IK (MineZone 무관하게 항상 활성).
        /// 수갑 없음  → 도구 IK (MineZone + useIK 조건 그대로).
        /// </summary>
        private void RefreshHandcuffIK()
        {
            if (_armIK == null) return;

            bool hasHandcuffs = _inventory != null && _inventory.Handcuffs > 0;

            if (hasHandcuffs)
            {
                _armIK.SetHandcuffMode(true);
            }
            else
            {
                _armIK.SetHandcuffMode(false);
                // 수갑 해제 후 도구 IK 복원
                var tool = CurrentTool;
                if (tool != null && tool.useIK && _inMineZone)
                    _armIK.EnableIK(tool.ikTargetLeft, tool.ikTargetRight);
                else
                    _armIK.DisableIK();
            }
        }

        private GameObject GetTool(int index)
        {
            if (tools == null || index < 0 || index >= tools.Length) return null;
            return tools[index];
        }
    }
}
