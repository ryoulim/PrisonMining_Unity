# ParrelSync 멀티플레이어 테스트 가이드

이 문서는 `ngo-multiplayer` 브랜치의 NGO 멀티플레이어를 ParrelSync로 로컬 테스트하는 방법을 정리합니다.

---

## ParrelSync란

동일 Unity 프로젝트를 **심볼릭 링크**로 여러 개 복제해서 에디터 여러 개를 동시에 실행할 수 있게 해주는 툴. 빌드 없이 Host-Client 테스트가 가능해 NGO 개발에 사실상 표준.

- 공식 저장소: <https://github.com/VeriorPies/ParrelSync>
- 이 프로젝트엔 이미 설치됨 (`Packages/manifest.json`에 추가)

---

## 1. 클론 생성

Unity Editor에서:

1. 상단 메뉴 바 → **`ParrelSync` → `Clones Manager`** 클릭
2. 열린 창에서 **`Add new clone`** 버튼 클릭
3. 클론 생성 대기 (프로젝트 크기에 따라 1~3분, 파일 복사가 아니라 심볼릭 링크이므로 디스크 부담은 작음)
4. 완료되면 창에 `Clone 0` 항목이 나타남

## 2. 두 에디터 동시 실행

- **원본 에디터**: 지금 열려 있는 Unity. 이게 **Host** 역할
- **클론 에디터**: 방금 만든 Clone 0에서 **`Open in New Editor`** 버튼 클릭 → 새 창 열림

두 창 모두 같은 씬(`PrisonMiningPrototype`)이 로드됩니다.

## 3. 접속 순서

1. **원본 에디터**에서 **Play** 버튼 → 좌상단 OnGUI 메뉴에 `── NGO Bootstrap ──` 패널 표시
   - Address: `127.0.0.1`, Port: `7777` 확인
   - **`Host (Server + Local Client)`** 클릭 → 호스트 플레이어 등장

2. **클론 에디터**에서 **Play** 버튼 → 같은 메뉴에서 **`Client (Connect)`** 클릭
   - 호스트에 접속 → 두 번째 플레이어 등장
   - 원본 에디터 화면에도 상대 플레이어가 보여야 정상

## 4. 확인 포인트

| 체크 항목 | 예상 동작 | 관련 코드 |
|---|---|---|
| 두 플레이어가 서로의 움직임을 봄 | ClientNetworkTransform 작동 중 | `Player_Networked.prefab` |
| 호스트/클라 모두 자기 캐릭터만 조이스틱으로 움직임 | IsOwner 가드 작동 | `PlayerController.FixedUpdate()` |
| 호스트 화면 좌상단 UI 인벤토리가 자기 값만 표시 | PlayerInventory NetworkVariable + 로컬 매핑 | `PlayerInventory`, `GameManager.RegisterLocalPlayer` |
| Prisoner가 두 화면 모두에서 같은 위치로 움직임 | 서버 AI + NetworkTransform 복제 | `Prisoner.FixedUpdate()` |
| 감옥 문이 양쪽 화면 모두에서 동시에 열림 | Jail ClientRpc 작동 | `Jail.OpenDoorClientRpc` |
| 호스트에서 `1` 키 누르면 양쪽 모두 GameOver UI 뜸 | GameOverClientRpc 브로드캐스트 | `GameManager.GameOverClientRpc` |

## 5. 흔한 문제 해결

| 증상 | 원인 | 해결 |
|---|---|---|
| Client가 접속 못함 | 호스트가 아직 Host 안 눌렀음 | 순서: Host 먼저 → Client |
| 플레이어가 안 보임 | NetworkObject 누락 또는 PlayerPrefab 미지정 | Inspector에서 `NetworkManager` 선택해 `PlayerPrefab` 확인 |
| 플레이어가 움직이지만 리모트에 안 보임 | NetworkTransform 설정 누락 | Player prefab의 NetworkTransform 컴포넌트 확인 |
| 인벤토리 값이 이상함 | PlayerInventory 자동 등록 실패 | `GameManager._inventory` 필드는 이제 로컬 플레이어 자동 연결. 기존 인스펙터에 다른 값이 있으면 비워두세요 |
| 클론 에디터에서 씬을 수정하면 원본에도 반영됨 | ParrelSync는 Assets 폴더를 공유하기 때문 | 클론에선 **씬을 수정하지 말고** 테스트만. 수정은 원본에서 |

---

## 추가 팁

### 클론 에디터 구분

ParrelSync는 클론 에디터 창 제목에 `(Clone)` 마커를 달아줍니다. 실행 중인 에디터가 원본인지 클론인지 헷갈릴 때 유용.

### 3인 이상 테스트

Clones Manager에서 `Add new clone`을 반복 클릭하면 Clone 1, Clone 2... 추가 가능. 4~5인까지는 안정적으로 동작.

### 콘솔 로그 구분

원본과 클론이 각자 자기 콘솔에 로그를 찍습니다. `Debug.Log("[Host]...")` / `Debug.Log("[Client]...")` 같은 접두어를 쓰면 구분 쉬움. 또는 `NetworkManager.Singleton.IsServer ? "Host" : "Client"` 로 동적 표시.

### Dedicated Server 스타일 테스트

ParrelSync 클론에서 `Server (Dedicated)` 버튼을 누르면 NGO의 Server 모드로 돌아갑니다 (로컬 클라이언트 없이). 이걸로 Dedicated Server 동작을 에디터에서 미리 검증 가능.
