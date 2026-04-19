# NGO Multiplayer Conversion Notes

이 브랜치(`ngo-multiplayer`)는 싱글플레이어 프로젝트를 Unity Netcode for GameObjects(NGO) 기반 호스트 권위(Host-Authoritative) 멀티플레이어로 전환하는 **학습용 레퍼런스**입니다.

싱글플레이어 완성본은 `urp-migration` 브랜치에 보존되어 있습니다.

---

## 설계 모델: 호스트 권위 (Host-Authoritative)

```
┌─ Host (Server + Local Client) ────────┐     ┌─ Remote Client ─────┐
│  • 모든 게임 로직 실행                  │ ←→ │  • 입력 송신         │
│  • 물리 시뮬레이션                     │     │  • 렌더링            │
│  • AI(Prisoner, Workers)              │     │  • UI 표시           │
│  • 재화/점수/상태 판정                  │     │  • 자기 캐릭터 조종   │
└──────────────────────────────────────┘     └────────────────────┘
```

**장점**: 구현이 단순, 서버 인프라 불필요
**한계**: 치팅에 약함 (호스트 = 한 플레이어), Dedicated Server 배포 시엔 호스트만 서버로 분리

Dedicated Server 빌드 시엔 `NetworkBootstrap.StartServer()`만 호출하면 동일 코드가 헤드리스로 작동합니다.

---

## 핵심 패턴 3가지

### 1. NetworkObject + NetworkBehaviour

네트워크 복제 대상이 되려면 두 가지가 필요:
- **프리팹/씬 오브젝트에 `NetworkObject` 컴포넌트**
- **스크립트는 `NetworkBehaviour` 상속**

이 프로젝트의 변환 대상:
| 대상 | 위치 | 이유 |
|---|---|---|
| `Player_Networked.prefab` | 동적 스폰 | 접속한 클라이언트마다 스폰 |
| `Prisoner_Dummy.prefab` | 동적 스폰 | 서버가 주기적으로 스폰 |
| GameManager (씬) | In-Scene Placed | 씬에 하나만 존재, 서버-클라 동일 오브젝트 |
| Jail (씬) | In-Scene Placed | 동일 |
| PrisonerReception (PrisonSpawner) (씬) | In-Scene Placed | 서버에서만 스폰 로직 실행 |

### 2. Ownership — IsOwner / IsServer

- **`IsOwner`**: "이 클라이언트가 이 오브젝트의 주인인가?"
  - `NetworkManager.NetworkConfig.PlayerPrefab`으로 스폰된 PlayerObject는 접속 클라가 Owner
  - 입력 읽기, 카메라 세팅은 `IsOwner` 에서만
  - 예: [PlayerController.Update()](Assets/Scripts/PrisonMining/Player/PlayerController.cs) 의 `if (!IsOwner) return;`

- **`IsServer`**: "이 코드가 서버(Host 포함) 에서 돌고 있나?"
  - 게임 상태 변경 (수감자 수 증가, 점수 업데이트, 게임 종료 판정)
  - 월드 상호작용 판정
  - 예: [PrisonManager.IncrementCapturedPrisoners()](Assets/Scripts/PrisonMining/Core/PrisonManager.cs) 의 `if (!IsServer) return;`

### 3. 데이터/이벤트 전달 3가지 방식

| 방식 | 용도 | 예시 |
|---|---|---|
| **NetworkVariable<T>** | 지속 상태 (점수, 재화, HP 등) | [PlayerInventory._money](Assets/Scripts/PrisonMining/Player/PlayerInventory.cs), [PrisonManager._capturedPrisoners](Assets/Scripts/PrisonMining/Core/PrisonManager.cs) |
| **ServerRpc** | 클라이언트 → 서버 요청 | [PlayerInventory.AddOresServerRpc()](Assets/Scripts/PrisonMining/Player/PlayerInventory.cs) |
| **ClientRpc** | 서버 → 모든 클라 브로드캐스트 (트리거, 연출) | [Jail.OpenDoorClientRpc()](Assets/Scripts/PrisonMining/Core/Jail.cs), [GameManager.GameOverClientRpc()](Assets/Scripts/PrisonMining/Core/GameManager.cs) |

**선택 가이드**:
- 값이 있고 나중 접속자도 받아야 함 → NetworkVariable
- 일회성 요청 (버튼 눌림 같은) → RPC
- 지속 상태 + 변경 알림 조합 → NetworkVariable + OnValueChanged

---

## 파일별 변환 요약

### ✅ 완전 전환

| 파일 | 변환 내용 |
|---|---|
| `Network/NetworkBootstrap.cs` | 신규 — Host/Server/Client 메뉴 + 자동 시작 |
| `Network/NetAuthority.cs` | 신규 — `IsServerOrOffline` 헬퍼 (점진적 가드) |
| `Player/PlayerController.cs` | NetworkBehaviour, `IsOwner` 가드로 입력 제한 |
| `Player/PlayerInventory.cs` | NetworkBehaviour + NetworkVariable<int/long>, ServerRpc로 쓰기 |
| `Core/GameManager.cs` | NetworkBehaviour, GameOver를 ClientRpc로 브로드캐스트, 로컬 Player/Inventory 등록 |
| `Core/PrisonManager.cs` | NetworkBehaviour + NetworkVariable<int>로 capturedPrisoners 동기화 |
| `Core/Prisoner.cs` | NetworkBehaviour, 서버에서만 AI 구동, 비주얼 트리거는 ClientRpc |
| `Core/PrisonerReception.cs` | NetworkBehaviour, 서버에서만 `NetworkObject.Spawn()` |
| `Core/Jail.cs` | NetworkBehaviour, 문 애니메이션 ClientRpc, 확장 연출 ClientRpc |

### 🟡 부분 전환 (호스트 전용 가드만)

| 파일 | 가드 적용 |
|---|---|
| `MapObjects/PurchaseZone.cs` | `NetAuthority.IsServerOrOffline` 체크로 구매 처리 호스트 전용 |

### ⏳ 미전환 (학습 확장 과제)

아래는 현재 싱글 플레이 수준으로 남아 있음. 다중 플레이어 환경에서 동작 이슈가 있을 수 있으며, 학습 확장 과제로 남깁니다.

- `Units/PoliceWorkerAI.cs`, `Units/PrisonerWorkerAI.cs`
  - UniTask AI가 각 클라에서 독립적으로 돌아가 상태 드리프트 가능
  - **권장**: NetworkBehaviour화 + `IsServer` 가드 + ItemStackDisplay 카운트 NetworkVariable
- `MapObjects/Machine.cs`, `MapObjects/Table.cs`, `MapObjects/Conveyor.cs`
  - 코루틴 기반 생산/변환 로직이 각 클라 로컬
  - **권장**: NetworkBehaviour화 + 생산 타이밍 서버 권위
- `MapObjects/RockNode.cs`, `MapObjects/RockSpawner.cs`
  - 돌은 각 클라 로컬 인스턴스. 채굴 결과는 PlayerInventory(ServerRpc 경유)로 동기화됨
  - **한계**: 한 플레이어가 돌을 깬 걸 다른 플레이어가 보지 못함
  - **권장**: RockNode를 NetworkBehaviour + 파괴 ClientRpc
- `Core/ZoneProgressionManager.cs`
  - 존 잠금/해금 이벤트 체인이 클라 로컬
  - **권장**: 해금 상태를 NetworkVariable<uint>(비트마스크)로 동기화 + 컷씬 ClientRpc
- `Core/FacilityManager.cs`
  - 시설 상태 로컬
  - **권장**: 시설 잠금 상태 NetworkVariable

---

## Editor 설정 가이드 (자동 완료됨)

이 브랜치에서 MCP 스크립트로 자동 적용된 내용:

1. **씬에 `NetworkManager` 게임오브젝트 추가**
   - `NetworkManager` + `UnityTransport` + `NetworkBootstrap` 컴포넌트
   - `NetworkManager.NetworkConfig.PlayerPrefab` = `Assets/Prefabs/Player_Networked.prefab`
   - `NetworkManager.NetworkConfig.Prefabs` 에 Prisoner_Dummy 등록

2. **씬 NetworkBehaviour들에 `NetworkObject` 추가**
   - `System/GameManager` (GameManager + PrisonManager 포함)
   - Jail (씬 내 Jail 오브젝트)
   - PrisonerReception (PrisonSpawner)

3. **프리팹 수정**
   - 씬의 `Player` → `Assets/Prefabs/Player_Networked.prefab` 으로 추출
     - `NetworkObject` + `NetworkTransform` 추가
     - 씬 인스턴스 제거 (NetworkManager가 자동 스폰)
   - `Assets/Prefabs/Prisoner_Dummy.prefab`
     - `NetworkObject` + `NetworkTransform` 추가

---

## 테스트 방법

### 옵션 A: ParrelSync (추천)

Package Manager에서 [ParrelSync](https://github.com/VeriorPies/ParrelSync) 설치 (Git URL: `https://github.com/VeriorPies/ParrelSync.git?path=/ParrelSync`).

1. Window → ParrelSync → Clones Manager → Add new clone
2. 원본 에디터에서 Play → 좌상단 OnGUI 메뉴에서 **Host**
3. 클론 에디터에서 Play → **Client**

### 옵션 B: 빌드 + 에디터

1. Build Settings → 현재 씬 빌드
2. 빌드된 실행파일 실행 → **Host**
3. 에디터에서 Play → **Client**

### 옵션 C: Dedicated Server

1. Player Settings → Server Build 체크 + 빌드
2. 빌드 실행: `./PrisonMining.exe -batchmode -nographics`
3. 클라이언트에서 접속

---

## 알려진 제약

현재 구현은 **학습 레퍼런스**이므로 아래는 의도된 한계입니다:

- 채굴한 돌이 다른 플레이어에게 안 보임 (각자 로컬 돌)
- Worker/Machine 등은 각 클라에서 독립 실행 (상태 드리프트 가능)
- 클라이언트 예측/재조정 없음 (단순 ClientNetworkTransform)
- Relay/Lobby 미연동 (동일 LAN 또는 localhost 테스트 전용)
- 치팅 방지 없음 (호스트가 모든 것을 결정)

학습을 더 깊이 하고 싶다면 위 "미전환" 섹션을 하나씩 NetworkBehaviour 화하면서 패턴을 체득하는 게 가장 좋습니다.

---

## 다음 확장 단계 제안

1. **Rock 네트워크화** — 가장 작업량 적으면서 체감 큰 개선
2. **Worker AI 서버 전용화** — UniTask AI를 서버에서만 돌리고 ItemStackDisplay를 NetworkVariable로
3. **ZoneProgressionManager 서버 권위** — 해금 상태 동기화
4. **Relay 연동** — Unity Gaming Services Relay로 NAT 넘어 접속 가능하게
5. **Lobby 매치메이킹** — Unity Lobby 패키지
