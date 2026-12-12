# 샴푸의 요정 개발 인계

## 이어서 할 일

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
