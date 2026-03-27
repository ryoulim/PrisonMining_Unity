# 프로젝트 사용 에셋 및 플러그인 출처 정리

---

## 1. Assets/AddOns (에셋스토어 구매 에셋)

| 에셋명 | 제작자 | 경로 | 설명 |
|--------|--------|------|------|
| Low Poly Factory Machine Pack | EKstudio | AddOns/EKstudio | 로우폴리 공장 기계 모델 (컨베이어, 머신, 벽체, 프롭 등) |
| Stylized Characters (char01~05, alien) | Floreswa | AddOns/Floreswa | 스타일라이즈드 캐릭터 모델 팩 |
| Computer Devices (Monitor 등) | JustPlay | AddOns/JustPlay | 컴퓨터 및 모니터 3D 모델 |
| Human Animations Pack | Kevin Iglesias | AddOns/Kevin Iglesias | 남녀 인간 캐릭터 애니메이션 (이동, 유휴, 작업, 소셜) |
| 11 Hat Models (v2.0.0) | Mg3D | AddOns/Mg3D_Hats | 경찰 모자, 콧수염 등 11종 모자 모델 (URP 지원) |
| Rocks Stylized | 미확인 | AddOns/Rocks Stylized | 스타일라이즈드 바위/돌 에셋 |
| Low Poly Environment | Skyden_Games | AddOns/Skyden_Games | 로우폴리 환경 에셋 |
| Dungeon Pack | TMI | AddOns/TMI - Dungeon | 던전 환경 에셋 (복도, 방, 문, 가구, 조명 등) |
| Tables and Chairs | 미확인 | AddOns/Tables and Chairs | 테이블·의자 가구 에셋 |

---

## 2. Assets/Plugins (플러그인)

### DOTween (Demigiant)
- **제작자**: Daniele Giardini - Demigiant
- **경로**: Plugins/Demigiant/DOTween
- **버전**: 확인 필요
- **웹사이트**: http://dotween.demigiant.com
- **라이센스**: http://dotween.demigiant.com/license.php
- **설명**: Unity 전용 트윈/애니메이션 라이브러리. 프로젝트 전반에서 스케일 팝인, 카메라 이동, UI 연출 등에 사용.

### TextMesh Pro
- **제작자**: Unity Technologies
- **경로**: Plugins/TextMesh Pro
- **버전**: 3.0.7 (UPM: com.unity.textmeshpro)
- **출처**: Unity 공식 패키지
- **설명**: 고품질 텍스트 렌더링 라이브러리.

### TextureMaker
- **제작자**: 미확인
- **경로**: Plugins/TextureMaker
- **설명**: 에디터 내 텍스처 생성 도구.

### TutorialInfo
- **제작자**: 미확인 (Unity 샘플 프로젝트 번들 추정)
- **경로**: Plugins/TutorialInfo
- **설명**: 튜토리얼 안내 UI 도구.

### Meshy Bridge (v0.2.1)
- **제작자**: Meshy (team@meshy.ai)
- **경로**: Plugins/ai.meshy
- **GitHub**: https://github.com/meshy-dev/meshy-unity-plugin
- **웹사이트**: https://www.meshy.ai
- **라이센스**: GPL-3.0
- **설명**: Meshy.ai에서 AI 생성 3D 모델을 Unity 에디터로 직접 임포트하는 브릿지 플러그인 (GLB, FBX, ZIP 지원).
- **의존성**: com.unity.formats.fbx 4.1.3, glTFast (Apache 2.0)

### Unity-MCP / AI Game Developer (v0.56.0)
- **제작자**: Ivan Murzak
- **경로**: Plugins/com.IvanMurzak
- **GitHub**: https://github.com/IvanMurzak/Unity-MCP
- **Asset Store**: https://u3d.as/3wsw
- **라이센스**: MIT
- **설명**: Model Context Protocol(MCP) 기반 AI 게임 개발 어시스턴트. Claude Code, Cursor, Copilot 등 AI 클라이언트와 Unity 에디터를 연결해 씬 조작, 스크립트 실행, 에셋 관리 등을 자동화.

---

## 3. Package Manager (UPM) 패키지

| 패키지 | 버전 | 설명 |
|--------|------|------|
| com.ivanmurzak.unity.mcp | 0.56.0 | AI Game Developer (위 항목과 동일) |
| com.unity.collab-proxy | 2.12.4 | Unity Version Control (Plastic SCM) |
| com.unity.feature.2d | 2.0.1 | 2D 기능 모음 |
| com.unity.feature.characters-animation | 1.0.0 | 캐릭터 & 애니메이션 기능 모음 |
| com.unity.feature.development | 1.0.1 | 개발 도구 기능 모음 |
| com.unity.textmeshpro | 3.0.7 | TextMesh Pro |
| com.unity.timeline | 1.7.7 | Timeline 시스템 |
| com.unity.ugui | 1.0.0 | Unity UI (uGUI) |
| com.unity.visualscripting | 1.9.4 | Visual Scripting |

> 위 외에도 AI, Animation Rigging, Physics, Input System 등 Unity 기본 내장 모듈 다수 포함.

---

## 요약

| 구분 | 수량 |
|------|------|
| AddOns (에셋스토어 에셋) | 9개 |
| Plugins (외부 플러그인) | 6개 |
| UPM 주요 패키지 | 9개 |
