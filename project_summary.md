# PrisonMining 프로젝트 요약

## 게임 개요

**PrisonMining**은 Unity 기반 3D 아이들 게임입니다.
플레이어가 광산을 채굴해 수갑을 제작하고, 죄수를 수속시켜 감옥에 수감하는 경제 루프 시뮬레이션입니다.

---

## 게임 플로우

```
채굴 (광석 획득)
  → 기계 (광석 → 수갑)
  → 테이블 (수갑 → 돈)
  → 죄수 수속 (수갑 장착)
  → 감옥 수감 (점수 증가)
  → 목표 달성 → 게임 종료
```

---

## 주요 구현 시스템

### 1. 플레이어 시스템

- **이동**: 가상 조이스틱 / 키보드 입력으로 캐릭터 이동
- **채굴**: 도구 타입에 따라 자동 연타(`continuousHit`) 또는 애니메이션 이벤트 기반 타격
- **도구 전환**: 곡괭이 → 드릴 → 중장비 업그레이드 (PurchaseZone 구매)
- **인벤토리**: 광석 / 수갑 / 돈 3종 보유량 관리, 도구별 최대 광석 제한

### 2. 도구 시스템

- `MiningTool` 컴포넌트에 도구별 속성 집약 (타격 방식, IK 여부, 최대 보유량, 루프 사운드, 높이 보정)
- `PlayerToolController`가 도구 배열 관리 → 전환 시 Animator Override Controller 교체
- 중장비 탑승 시 플레이어 비주얼 모델 Y축 보정으로 탑승 연출

### 3. 광석 / 바위 시스템

- `RockNode`: HP 기반 내구도 → 파괴 시 VFX + 광석 스폰
- `RockSpawner`: columns×rows 그리드 배치, 파괴 후 자동 리스폰
- 파괴 이펙트: VFX 프리팹 또는 절차적 파편 생성 (오브젝트 풀 활용)

### 4. 경제 루프

- **기계(Machine)**: 광석 소비 → 컨베이어 이동 → 수갑 생성 (코루틴 기반 순차 처리)
- **테이블(Table)**: 수갑 → 죄수 수속 → 돈 생성 → 플레이어 픽업
- **3D 스택 시각화**: `ItemStackDisplay`가 아이템을 그리드로 쌓아 보여줌, 개수 증가 시 속도 자동 가속

### 5. 죄수 시스템

- `Prisoner`: 4단계 상태 머신 (Spawning → InQueue → MovingToPrison → InJail)
- `PrisonerReception`: spawnInterval 간격으로 죄수 스폰 → 데스크 수속 → 경로 방류
- 경로 순회: 웨이포인트 배열 + 감옥 슬롯 좌표를 조합한 Vector3 배열 기반 이동

### 6. 감옥(Jail) 시스템

- 슬롯 그리드: 설정된 영역 크기와 간격으로 수감 위치 자동 계산
- 문 개폐: `TriggerProxy`로 Prisoner 진입/이탈 감지 → `JailDoor` 회전 (경첩 기준 Y축 공전)
- 목표 달성(`CapturedPrisoners >= targetCount`) → `OnGameComplete` 이벤트 발행

### 7. AI 워커 시스템

- **PrisonerWorkerAI**: 바위 탐색(행 우선 + 시야 방향 가중치) → 이동 → 채굴 → 광석 스폰 루프
- **PoliceWorkerAI**: 수갑 수거 → 테이블 납품 루프, `rb.MovePosition()` 기반 물리 이동

### 8. 게임 진행 / 구역 해제

- `ZoneProgressionManager`: 특정 조건(돈 20 획득, 구매 완료 등) 달성 시 새 구역 해제
- `FacilityManager`: 광석/돈/죄수 수 AND 조건 충족 시 발판 활성화
- Zone1 최초 해제 시 카메라 컷신: 조이스틱 잠금 → 카메라 이동 → 팝인 애니메이션 → 복귀

### 9. 사운드 시스템

- `Resources/SFX` 폴더에서 AudioClip 자동 로드
- 프레임 내 중복 재생 방지 (`_frameDedupSet`)
- 피치 점진 상승 (`PlayEscalated`), 루프 사운드, `SoundBalanceSettings` SO로 클립별 볼륨 조정

### 10. UI 시스템

- **MVVM 패턴**: `PlayerInventory`(Model) → `GameViewModel`(ViewModel) → `HUDView`(View)
- **VirtualJoystick**: 화면 경계 내 범위 제한, 컷신 중 `SetLocked()`으로 입력 차단
- **GoalArrowController**: 현재 목표 지점을 화살표 UI로 안내, TriggerProxy + 인벤토리 변경으로 목표 전진
- **IdleUIController**: 플레이어 비이동 시 유휴 안내 UI 표시

---

## 주요 기술 및 패턴

### 아키텍처

| 패턴 | 적용 위치 |
|------|-----------|
| 싱글톤 + 정적 브리지 | GameManager → 모든 서브매니저 |
| 관찰자 (C# event/Action) | 인벤토리, 감옥, 구매 완료 등 전 시스템 |
| MVVM | PlayerInventory → GameViewModel → HUDView |
| 오브젝트 풀링 | RockBreakVFX, 아이템, 죄수 등 반복 생성 오브젝트 |
| 코루틴 상태 머신 | 기계 처리, 죄수 스폰, 감옥 확장 연출 |
| 전략 패턴 | 도구별 타격 방식 (continuousHit vs 이벤트) |

### 렌더링 / 애니메이션

| 기술 | 설명 |
|------|------|
| Animator Override Controller | 도구 전환 시 애니메이터 클립 교체 |
| Animation Rigging (TwoBoneIK) | 도구 파지 IK, 수갑 장착 IK |
| DOTween | 팝인 스케일, 카메라 이동, 컬러 트윈 등 연출 전반 |
| Rigidbody Interpolation | PoliceWorkerAI: FixedUpdate 이동 + Interpolate 모드로 부드러운 렌더링 |

### 수학적 계산

| 계산 | 위치 |
|------|------|
| 고정각 카메라 거리 계산 | `CameraFollow`: `requiredDist = heightDif / -forward.y` |
| 경첩 기준 문 회전 | `JailDoor`: pivot → door 벡터 회전 후 위치 적용 |
| Two-Bone IK 솔버 | `PrisonerHandcuffIK`: 코사인 법칙으로 팔꿈치 각도 계산 |
| 바위 우선순위 점수 | `PrisonerWorkerAI`: 거리 × (1 - FOV × forwardBias) |

### 성능 최적화

- 오브젝트 풀로 VFX, 아이템, 죄수 재사용
- `Physics.OverlapSphereNonAlloc`으로 GC 최소화
- 프레임 내 사운드 중복 재생 방지
- SkinnedMeshRenderer `updateWhenOffscreen`, Rigidbody `interpolation` 설정 최적화

---

## 프로젝트 구조

```
Scripts/PrisonMining/
├── Core/          GameManager, PrisonManager, FacilityManager,
│                  ZoneProgressionManager, Prisoner, PrisonerReception,
│                  Jail, JailDoor, SoundManager, ObjectPoolManager
├── Player/        PlayerController, PlayerInventory, PlayerToolController,
│                  PlayerArmIK, BackpackDisplay, VirtualJoystick
├── MapObjects/    MiningTool, RockNode, RockSpawner, Machine, Conveyor,
│                  Table, PurchaseZone, MineZone, TriggerProxy
├── Units/         PrisonerWorkerAI, PoliceWorkerAI
└── UI/            HUDView, GameViewModel, IdleUIController,
                   GoalArrowController, ItemCounter, VolumeSlider
```
