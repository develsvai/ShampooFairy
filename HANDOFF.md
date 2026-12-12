# 샴푸의 요정 개발 인계

## 현재 작업 · 2026-12-13

Git 저장소가 생성된 상태이며 사용자 지시에 따라 `develop_haru2`에서 새로 만든 `develop_Beda`에서 작업한다. 아래 초기 인계의 Git 초기화/main 커밋 요청은 과거 기록이다. `.loom/`은 추적하거나 커밋하지 않는다. 현재 환경에는 `loom` 실행 파일이 없어 Loom 시작 명령을 실행할 수 없었다.

Unity `6000.7.0f1`에서 `ShampooFairy/Assets/Scenes/PortalHouse.unity`를 열어 작업했다. 기본은 요정 3D·바이러스 2D이며, 두 역할 모두 Tab 또는 Esc 개인 설정에서 2D/3D를 즉시 전환한다. T는 혼자 플레이 팀 전환이다. 2D 그림은 `Downloads/cartoon-manor-v28`에서 가져왔다. 배치와 시스템 설정은 기존 Unity 3D가 기준이다.

- `MvpVirusView/Props/Effects/Art.cs`: 2D 표현. 실제 씬의 가구·러그·소품과 벽 위치를 읽는다. 3D 스킬 효과의 입자·광선·물 접촉점과 상태 타이머를 공유한다.
- `MvpFirstPerson.cs`, `MvpLanPlay.cs`, `ManorLan.cs`: 각 입력에 2D 화면 기준/3D 시선 기준 이동 정보를 포함한다. 시점은 로컬 설정이며 경기 상태와 독립적이다. LAN 프로토콜은 SFN4이며 양쪽 PC 모두 v22를 사용한다. 이전 v21/SFN3과 호환되지 않는다.
- Unity 메뉴 `Shampoo Fairy → Dimensions`에서 요정/바이러스 화면, 스킬 효과 정지 화면, `Validate Shared World` 검사를 실행할 수 있다. 검사 결과는 `ShampooFairy/Logs/Dimensions-validation.txt`에 기록된다.
- `Validate LAN Dimensions`는 실제 TCP 연결, `Windows LAN Probe`는 두 프로세스 검사용이다. 실제 두 PC의 공유기·방화벽 환경은 아직 확인하지 않았다. 일부 소품은 v28 전용 그림이 없어 간단한 2D 도형으로 표현한다.
- 검증: 공유 월드 64개, LAN 65개 통과. Windows Probe 두 프로세스에서 반복 시점 전환, 이동·점프·스킬·피격·정화·포탈 정지·감염 동기화가 모두 성공했다. 숨긴 창에서는 `-manorNoCapture`를 추가해 렌더 프레임 캡처 대기를 생략한다. 결과는 `ShampooFairy/Logs/LAN-dimensions-validation.txt`, `Logs/TwoProcess/host-final.log`, `guest-final.log`에 보관했다.
- Windows 배포: `ShampooFairy/Builds/Bubble Manor v22 Windows x64.zip` (약 70 MB). 일반 플레이 빌드이며 Probe 코드는 포함하지 않는다. ZIP에 실행 안내와 필요한 런타임 파일을 포함했고 디버그 백업 폴더는 제외했다.

2D/3D 혼합 시점과 LAN 호환 작업은 사용자 요청에 따라 `develop_Beda`에 커밋한다. 현재 안내와 조작은 [docs/mvp.md](docs/mvp.md)의 v22 절을 참고한다.

## 초기 인계 기록 · 2026-12-12

사용자가 요청한 다음 작업은 바깥쪽 `shampoo_fairy/`에서 Git 저장소를 초기화하고 `main`에 첫 커밋을 만드는 것이다. 2026-12-12 인계 시점에는 이 폴더에 Git 저장소가 없었다. 기존 Work 세션에서는 `.git` 생성 권한이 없어 초기화 단계에서 멈췄다.

1. 현재 저장소와 커밋 상태를 먼저 확인한다. 아직 저장소가 없으면 `docs/`와 `ShampooFairy/`가 나란히 있는 폴더에서 `git init -b main`을 실행한다.
2. 루트의 `.gitignore`, `docs/`, `ShampooFairy/`를 스테이징한다. 씬과 에셋의 `.meta`, `Packages/packages-lock.json`, `ProjectSettings/`가 포함되고 Unity가 생성한 `Library/`, `Temp/`, `Logs/`, `UserSettings/`가 제외됐는지 확인한다.
3. 첫 커밋을 만들고 현재 브랜치, 커밋 해시, 작업 트리 상태를 사용자에게 알려 준다.

## 프로젝트 위치와 설정

| 항목 | 확인한 값 |
|---|---|
| 로컬 작업 폴더 | `~/Desktop/shampoo_fairy/` |
| 기획서 | [샴푸의 요정 GDD v0.3](shampoo_fairy_GDD_v0.3.md) |
| Unity Hub에서 열 폴더 | `ShampooFairy/` |
| 팀 공통 Unity Editor | `6000.7.0f1` |
| 시작 씬 | `ShampooFairy/Assets/Scenes/SampleScene.unity` |
| 렌더링 및 입력 | URP `17.7.0`, Input System `6.7.0` |

프로젝트 압축을 풀고 원본 파일 51개를 대조했다. 시작 씬, PC·모바일 렌더러, 입력 액션 연결을 확인했다. 이전 Work 세션의 배치 실행은 패키지 관리자의 로컬 소켓 권한 오류로 첫 임포트 전에 중단됐다. 해당 세션에서는 플레이 모드와 빌드를 검증하지 못했다. 기획서에서 대상 플랫폼과 2D·3D 선택은 아직 논의 중이다.
