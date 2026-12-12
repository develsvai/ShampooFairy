# 샴푸의 요정 개발 인계

## 버블 저택 v26 · 2026-12-13

작업 브랜치는 `develop_haru2`다. 작업 전에 [저장소 규칙](AGENTS.md)과 현재 브랜치를 확인한다. `.loom/`은 로컬 전용이며 Git에서 추적하지 않는다. Git 초기화와 첫 커밋은 완료됐다.

| 항목 | 위치 또는 설정 |
| --- | --- |
| Unity Hub에서 열 폴더 | `ShampooFairy/` |
| Unity Editor | `6000.7.0f1` |
| 게임 씬 | [PortalHouse.unity](ShampooFairy/Assets/Scenes/PortalHouse.unity) |
| 렌더링 및 입력 | URP `17.7.0`, Input System `6.7.0` |
| 기획과 조작 | [기획서](docs/shampoo_fairy_GDD_v0.3.md) · [플레이 가이드](docs/mvp.md) |

## 2D와 3D를 한 경기에서 사용하기

- 요정은 3D 1인칭, 바이러스는 2D로 시작한다. 직접 고른 시점은 기기에 저장된다. **Tab** 또는 **Esc → 내 시점**으로 전환한다. **T**는 혼자 플레이에서 팀 전환, **C**는 전술 지도다.
- `MvpFirstPerson.cs`와 `MvpLanPlay.cs`는 2D에서 화면 기준, 3D에서 시선 기준으로 이동을 처리한다. `ManorLan.cs`에서 방장이 입력을 받아 판정한다. LAN은 **SFN7**을 사용하므로 방장과 참가자 모두 v26으로 맞춘다.
- `MvpVirusView.cs`, `MvpVirusProps.cs`, `MvpVirusArt.cs`, `MvpVirusEffects.cs`는 Unity 씬의 벽·가구 위치, 스킬 입자·광선·물줄기 접촉점과 경기 상태를 읽어 2D에 표시한다. 2D 전용 그림은 [에셋 출처](docs/third-party-assets.md#사용자-제공-자료)에 기록했다.

## 공통 가구 배치

[배치 데이터](ShampooFairy/Assets/MVP/Editor/FurnitureLayout.json)를 수정한 뒤 `MvpBuilder.BuildBatch`로 씬을 다시 생성한다. 2D와 3D가 [같은 가구 180개](docs/mvp.md#가구-배치)와 충돌체를 쓴다. v25와 v26은 가구 위치가 달라 같은 LAN 방에 참여할 수 없다.

## 점검과 빌드

Unity의 **Shampoo Fairy → Dimensions**에서 두 시점을 미리 보고 **Validate Shared World**와 **Validate LAN Dimensions**를 실행한다. 결과는 각각 `ShampooFairy/Logs/Dimensions-validation.txt`와 `ShampooFairy/Logs/LAN-dimensions-validation.txt`에 기록된다.

[검증과 빌드 안내](docs/mvp.md#검증)에 Unity 배치 실행과 별도 프로세스 검사 방법을 정리했다. 일반 게임과 LAN 검사용 앱을 구분한다. 같은 기기의 루프백 검사 후 실제 두 컴퓨터에서도 서로 다른 시점을 선택하고 방 찾기와 참가, 시점 전환 중 이동·공격·정화·포탈 상호작용을 확인한다.
