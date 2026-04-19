using System;
using System.Threading;
using UnityEngine;
using DG.Tweening;
using Cysharp.Threading.Tasks;
using PrisonMining.Core;
using PrisonMining.MapObjects;
using PrisonMining.Network;

namespace PrisonMining.Units
{
    /// <summary>
    /// 경찰 워커 AI.
    /// HandCuffField1(수갑 수거)와 HandCuff to Money 테이블(수갑 납품) 사이를 왕복합니다.
    ///
    /// 흐름:
    ///   1. 테이블 대기점에서 HandCuffField1에 수갑이 쌓이길 기다림
    ///   2. HandCuffField1으로 이동 → maxCarry 개 또는 필드 소진까지 수거
    ///   3. 테이블로 귀환 → 전량 납품
    ///   4. 반복
    ///
    /// PurchaseZone.onPurchaseComplete → Activate() 를 드래그 연결하세요.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PoliceWorkerAI : MonoBehaviour
    {
        // ─────────────────────────────────────────
        // 인스펙터
        // ─────────────────────────────────────────

        [Header("이동")]
        [Tooltip("이동 속도")]
        public float moveSpeed = 3.5f;
        [Tooltip("목적지 도착 판정 거리")]
        public float arriveDistance = 0.5f;

        [Header("인벤토리")]
        [Tooltip("최대 소지 가능 수갑 개수")]
        public int maxCarry = 5;

        [Header("참조 - 필드")]
        [Tooltip("HandCuffField1 의 ItemStackDisplay (수갑 수거 대상)")]
        public ItemStackDisplay handcuffField;
        [Tooltip("HandCuffField1 앞 수거 대기 위치. null 이면 handcuffField 위치 사용.")]
        public Transform        fieldWaitPoint;

        [Header("참조 - 테이블")]
        [Tooltip("HandCuff to Money 의 ItemStackDisplay (수갑 납품 대상)")]
        public ItemStackDisplay tableHandcuffStack;
        [Tooltip("테이블 앞 대기 위치. null 이면 tableHandcuffStack 위치 사용.")]
        public Transform        tableWaitPoint;

        [Header("비주얼 인벤토리")]
        [Tooltip("이 유닛의 수갑 ItemStackDisplay (자식 오브젝트). 수갑만 표시합니다.")]
        public ItemStackDisplay handcuffDisplay;

        [Header("수갑 IK")]
        [Tooltip("수갑 소지 중 손 IK 컴포넌트. 비워두면 IK 미사용.")]
        public PrisonerHandcuffIK handcuffIK;

        [Header("활성화 애니메이션")]
        [Tooltip("활성화 시 스케일 팝인 시간 (초)")]
        public float activateDuration = 0.4f;

        // ─────────────────────────────────────────
        // 내부 상태
        // ─────────────────────────────────────────

        private enum State { Idle, WalkingToField, PickingUp, WalkingToTable, Delivering }

        private Rigidbody _rb;
        private Animator  _animator;

        private State _state = State.Idle;
        private int   _handcuffCount;

        private Vector3? _moveTarget;      // FixedUpdate 이동 목적지
        private bool     _isWalking;

        // ─────────────────────────────────────────
        // Unity 생명주기
        // ─────────────────────────────────────────

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.constraints   = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void Start()
        {
            _animator = GetComponentInChildren<Animator>();
            // 서버/호스트에서만 AI 루프 실행. 클라이언트는 물리 복제만 받음.
            if (NetAuthority.IsServerOrOffline)
                BehaviorLoopAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private void FixedUpdate()
        {
            if (!NetAuthority.IsServerOrOffline) return;
            if (_isWalking && _moveTarget.HasValue)
                PhysicsMove(_moveTarget.Value);
        }

        // ─────────────────────────────────────────
        // 공개 API
        // ─────────────────────────────────────────

        /// <summary>PurchaseZone.onPurchaseComplete에 드래그 연결하세요.</summary>
        public void Activate()
        {
            gameObject.SetActive(true);
            transform.localScale = Vector3.zero;
            transform.DOScale(Vector3.one, activateDuration).SetEase(Ease.OutBack);
        }

        // ─────────────────────────────────────────
        // 행동 루프
        // ─────────────────────────────────────────

        private async UniTaskVoid BehaviorLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    switch (_state)
                    {
                        // ── 대기: 필드에 수갑이 생길 때까지 테이블 대기점에서 기다림 ──
                        case State.Idle:
                            await UniTask.Delay(
                                TimeSpan.FromSeconds(handcuffField != null ? handcuffField.flyDuration : 0.3f),
                                cancellationToken: ct);
                            if (handcuffField != null
                                && handcuffField.StackCount > 0
                                && _handcuffCount < maxCarry)
                            {
                                SetState(State.WalkingToField);
                            }
                            break;

                        // ── 필드로 이동 ──
                        case State.WalkingToField:
                        {
                            Vector3 dest = fieldWaitPoint != null
                                ? fieldWaitPoint.position
                                : handcuffField.transform.position;
                            await WalkToAsync(dest, ct);
                            SetState(State.PickingUp);
                            break;
                        }

                        // ── 수갑 수거 ──
                        case State.PickingUp:
                            await PickupRoutineAsync(ct);
                            SetState(_handcuffCount > 0 ? State.WalkingToTable : State.Idle);
                            break;

                        // ── 테이블로 이동 ──
                        case State.WalkingToTable:
                        {
                            Vector3 dest = tableWaitPoint != null
                                ? tableWaitPoint.position
                                : tableHandcuffStack.transform.position;
                            await WalkToAsync(dest, ct);
                            SetState(State.Delivering);
                            break;
                        }

                        // ── 납품 ──
                        case State.Delivering:
                            await DeliverRoutineAsync(ct);
                            SetState(State.Idle);
                            break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // 오브젝트 파괴에 의한 정상 취소
            }
        }

        // ─────────────────────────────────────────
        // 수거 / 납품 루틴
        // ─────────────────────────────────────────

        private async UniTask PickupRoutineAsync(CancellationToken ct)
        {
            while (_handcuffCount < maxCarry
                   && handcuffField != null
                   && handcuffField.StackCount > 0)
            {
                bool done = false;

                // 필드 스택 → 내 디스플레이로 시각적 이동
                bool moved = handcuffField.MoveTo(handcuffDisplay, onArrival: () =>
                {
                    _handcuffCount++;
                    if (_handcuffCount == 1) handcuffIK?.Activate();
                    done = true;
                });

                if (!moved) break;

                await UniTask.WaitUntil(() => done, cancellationToken: ct);
                if (handcuffField != null)
                    await UniTask.Delay(
                        TimeSpan.FromSeconds(handcuffField.GetScaledDuration(handcuffField.flyDuration)),
                        cancellationToken: ct);
            }
        }

        private async UniTask DeliverRoutineAsync(CancellationToken ct)
        {
            while (_handcuffCount > 0
                   && handcuffDisplay != null
                   && tableHandcuffStack != null)
            {
                bool done = false;

                // 내 디스플레이 → 테이블 스택으로 시각적 이동
                bool moved = handcuffDisplay.MoveTo(tableHandcuffStack, onArrival: () =>
                {
                    _handcuffCount--;
                    if (_handcuffCount == 0) handcuffIK?.Deactivate();
                    done = true;
                });

                if (!moved) break;

                await UniTask.WaitUntil(() => done, cancellationToken: ct);
                if (handcuffDisplay != null)
                    await UniTask.Delay(
                        TimeSpan.FromSeconds(handcuffDisplay.GetScaledDuration(handcuffDisplay.flyDuration)),
                        cancellationToken: ct);
            }

            _handcuffCount = 0; // 안전 초기화
        }

        // ─────────────────────────────────────────
        // 이동
        // ─────────────────────────────────────────

        private async UniTask WalkToAsync(Vector3 destination, CancellationToken ct)
        {
            _moveTarget = destination;
            _isWalking  = true;
            SetAnimMoving(true);

            try
            {
                await UniTask.WaitUntil(() => HorizontalDist(destination) <= arriveDistance, cancellationToken: ct);
            }
            finally
            {
                _isWalking  = false;
                _moveTarget = null;
                SetAnimMoving(false);
            }
        }

        private void PhysicsMove(Vector3 target)
        {
            Vector3 dir = target - _rb.position;
            dir.y = 0f;
            float dist = dir.magnitude;
            if (dist < 0.01f) return;
            dir /= dist;

            _rb.MovePosition(_rb.position + dir * moveSpeed * Time.fixedDeltaTime);
            Quaternion rot = Quaternion.LookRotation(dir);
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, rot, 15f * Time.fixedDeltaTime));
        }

        // ─────────────────────────────────────────
        // 유틸리티
        // ─────────────────────────────────────────

        private void SetState(State newState) => _state = newState;

        private void SetAnimMoving(bool moving)
        {
            if (_animator != null) _animator.SetBool("IsMoving", moving);
        }

        private float HorizontalDist(Vector3 target)
        {
            Vector3 d = target - transform.position;
            d.y = 0f;
            return d.magnitude;
        }
    }
}
