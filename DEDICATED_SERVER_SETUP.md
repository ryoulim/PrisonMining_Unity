# Dedicated Server 빌드 설정

`ngo-multiplayer` 브랜치에서 Dedicated Server 빌드를 만들려면 별도 모듈이 필요합니다.

---

## 왜 별도 모듈인가

Unity 2022+부터 **Dedicated Server**가 독립 플랫폼으로 승격되었습니다:

| 구분 | 일반 Windows 빌드 | Dedicated Server (Windows) 빌드 |
|---|---|---|
| 그래픽 | 포함 (렌더러, 셰이더, 텍스처 전부) | **제거** — 바이너리 크기 절반 이하 |
| 오디오 | 포함 | 제거 |
| UI 시각 요소 | 포함 | 제거 |
| 실행 방식 | GUI 또는 `-batchmode -nographics` | 항상 헤드리스 |
| `Application.isBatchMode` | false (옵션으로 true) | 항상 true |

---

## 옵션 A: Dedicated Server 모듈 설치 (정석)

Unity Editor 종료 후 **Unity Hub** 에서:

1. 좌측 **Installs** 탭 클릭
2. 현재 사용 중인 버전 (예: `2022.3.62f2`) 찾기
3. 우측 **⚙ 기어 아이콘** → **Add modules** 클릭
4. **Dedicated Server Build Support** 섹션 확장
5. 원하는 타겟 체크:
   - `Windows Dedicated Server Build Support` — 로컬 개발/테스트용
   - `Linux Dedicated Server Build Support` — 클라우드 배포용 (대부분의 게임 서버 인프라가 Linux)
6. **Continue** → Install (다운로드 ~300MB)
7. 설치 완료 후 Unity 재시작 → Build Settings 에서 경고 사라지고 **Build And Run** 활성화

**장점**: 공식 지원, 최소 빌드, 배포에 가장 적합
**단점**: 추가 다운로드

---

## 옵션 B: 일반 Windows 빌드를 서버로 사용 (우회)

모듈 설치 없이 **일반 Windows 빌드** 를 배치 모드로 돌려도 서버가 됩니다.

1. Build Settings 에서 **Platform: Windows, Mac, Linux** 선택 (첫 항목)
2. Build → `PrisonMining.exe` 생성
3. 커맨드라인에서 실행:
   ```bash
   PrisonMining.exe -batchmode -nographics
   ```

`-batchmode -nographics` 플래그가 Unity 에게 "렌더 없이 돌리라"고 지시하고, `Application.isBatchMode` 가 true 가 되면서 [NetworkBootstrap.cs](Assets/Scripts/PrisonMining/Network/NetworkBootstrap.cs) 의 `_autoStartServerInHeadless` 분기가 자동으로 `StartServer()` 를 호출합니다.

**장점**: 모듈 설치 불필요, 개발 중 빠르게 테스트
**단점**: 빌드 크기 큼 (렌더러 포함), 완전 헤드리스 아님 (GPU 드라이버 로드 시도 가능)

---

## 포트 열기 (실제 배포 시)

- 기본 포트: **7777** (UDP) — UnityTransport 기본값
- 방화벽/보안 그룹에서 해당 포트 Inbound 허용 필요
- 포트는 [NetworkBootstrap.cs](Assets/Scripts/PrisonMining/Network/NetworkBootstrap.cs) 의 `_port` 필드 또는 런타임에 `UnityTransport.SetConnectionData()` 로 변경

---

## 추천

**학습 단계**: 옵션 B 로 충분. 모듈 설치 없이 바로 테스트.

**실제 프로덕션 (예: 클라우드 서버 배포)**: 옵션 A 필수. 빌드 크기, 메모리, 시작 시간 전부 유리. Linux 서버에 배포할 계획이면 `Linux Dedicated Server Build Support` 도 같이 설치.

---

## 실제 배포 인프라 (참고)

Dedicated Server를 실제 클라우드에 올리는 몇 가지 경로:

| 방식 | 설명 | 난이도 |
|---|---|---|
| **Unity Game Server Hosting (Multiplay)** | Unity 공식 매니지드 서버. 매치메이커 통합. | 중 |
| **AWS / GCP / Azure VM** | 빌드된 Linux 서버 바이너리를 VM 에 배포 | 중~고 |
| **Docker + Kubernetes** | 컨테이너 이미지로 패키징 후 오케스트레이션 | 고 |
| **Steam Datagram Relay** | Steam 게임이면 자체 Relay 사용 | 중 |

학습 단계에선 여기까지 진행할 필요 없고, **ParrelSync 로컬 테스트** 로 시작하는 게 최선.
