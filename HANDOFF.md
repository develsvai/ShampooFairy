# 샴푸의 요정 개발 인계

## 버블 저택 v31 · 2026-12-13

작업 브랜치는 `develop_haru2`다. 작업 전에 [저장소 규칙](AGENTS.md)과 현재 브랜치를 확인한다. `.loom/`은 로컬 전용이며 Git에서 추적하지 않는다. Git 초기화와 첫 커밋은 완료됐다.

| 항목 | 위치 또는 설정 |
| --- | --- |
| Unity Hub에서 열 폴더 | `ShampooFairy/` |
| Unity Editor | `6000.7.0f1` |
| 게임 씬 | [PortalHouse.unity](ShampooFairy/Assets/Scenes/PortalHouse.unity) |
| 렌더링 및 입력 | URP `17.7.0`, Input System `6.7.0` |
| 기획과 조작 | [기획서](docs/shampoo_fairy_GDD_v0.3.md) · [플레이 가이드](docs/mvp.md) |

## 2D와 3D를 한 경기에서 사용하기

- 요정은 3D 1인칭, 바이러스는 2D로 시작한다. 직접 고른 시점은 기기에 저장된다. **Tab** 또는 **Esc → 내 시점**으로 전환한다. **C**는 전술 지도다.
- `MvpFirstPerson.cs`와 `MvpLanPlay.cs`는 2D에서 화면 기준, 3D에서 시선 기준으로 이동을 처리한다. `ManorLan.cs`에서 방장이 입력을 받아 판정한다. 방 검색에 **Beacon 10**, 경기 통신에 **SFN 10**을 사용한다. 방장과 참가자 모두 v31로 맞춘다.
- `MvpVirusView.cs`, `MvpVirusProps.cs`, `MvpVirusArt.cs`, `MvpVirusEffects.cs`는 Unity 씬의 벽·가구 위치, 스킬 입자·광선·물줄기 접촉점과 경기 상태를 읽어 2D에 표시한다. 2D 전용 그림은 [에셋 출처](docs/third-party-assets.md#사용자-제공-자료)에 기록했다.
- `MvpFlatAnimation.cs`는 매 프레임 수평 이동량으로 캐릭터의 8방향을 결정한다. 원본 웹 v28의 스프라이트를 `0→1→2→1` 순서로 재생한다. 초당 프레임 수는 이동 중 바이러스 9, 요정 12, 대기 중 2.5다. 멈추면 마지막 이동 방향을 유지하며 마우스로 독립적으로 조준한다.
- 2D 미니맵 화살표는 전술 지도와 관전 중에도 `MvpFlatAnimation.Direction`을 따라간다. 3D에서는 카메라 시선을 표시하고 전술 지도에서는 캐릭터 방향을 표시한다.

## 바이러스 연출과 입력

- 오염 폭탄과 슬라임 연출은 별개다. `MvpFirstPerson.cs`에서 바이러스 우클릭은 두 입력 비트를 함께 보낸다. 방장이 재고가 있으면 오염 폭탄 하나를 사용하고 없으면 슬라임만 표시한다. R은 오염 폭탄, Enter는 연출 전용이다. 빈 곳에 좌클릭하면 진흙 배트를 휘두른다.
- `MvpVirusAction.cs`와 `MvpVirusEffects.cs`가 두 시점에서 같은 타이머를 사용한다. `ManorLan.cs`는 새 연출의 출발점·착지점을 공유한다. 오염·직격·부활 판정은 기존 `MvpBomb.cs`가 처리한다.
- `MvpLanHud.cs`의 홈에서 첫 경기 역할 선택을 지원한다. macOS 빌드는 한글 제품명을 유지하고 서명할 실행 파일에 버전별 영문 이름을 사용한다.
- 두 시점의 샴푸 피격 화면에 같은 거품 그림과 타이머를 적용한다. 정화는 한 펌프에 물줄기 하나가 퍼진다.

## 역할 고정과 스턴 관전

- **혼자 플레이**를 누르면 첫 경기부터 다섯 역할 중 하나를 고를 수 있다. 싱글·LAN 모두 경기 중에는 역할이 고정된다. **T**와 **숫자 1~4**로 팀이나 캐릭터를 바꿀 수 없다.
- `MvpSpectator.cs`는 바이러스가 제압되거나 요정이 폭탄에 직접 맞아 행동할 수 없는 동안에만 자동으로 관전을 시작한다. LAN에서는 방장이 스턴과 입력 차단을 판정한다. 기본 공격의 20초 정화 차단과 샴푸의 감속·시야 차단 중에는 계속 플레이한다.
- **A/D** 또는 **←/→**로 생존한 팀원을 바꾸고 **Tab**으로 시점을 전환한다. 생존한 팀원이 없으면 저택 전경을 보여 주고 팀원이 회복하면 다시 따라간다. 스턴이 끝나면 원래 캐릭터로 자동 복귀한다.

## 공통 가구 배치

[배치 데이터](ShampooFairy/Assets/MVP/Editor/FurnitureLayout.json)를 수정한 뒤 `MvpBuilder.BuildBatch`로 씬을 다시 생성한다. 2D와 3D가 [같은 가구 180개](docs/mvp.md#가구-배치)와 충돌체를 쓴다. v31은 v26의 가구 배치를 유지한다. 가구 위치나 통신 규약이 다른 이전 버전과는 같은 LAN 방에 참여할 수 없다.

## 점검과 빌드

Unity의 **Shampoo Fairy → Dimensions**에서 두 시점을 미리 보고 **Validate Shared World**와 **Validate LAN Dimensions**를 실행한다. 결과는 각각 `ShampooFairy/Logs/Dimensions-validation.txt`와 `ShampooFairy/Logs/LAN-dimensions-validation.txt`에 기록된다.

[검증과 빌드 안내](docs/mvp.md#검증)에 Unity 배치 실행과 별도 프로세스 검사 방법을 정리했다. 일반 게임과 LAN 검사용 앱을 구분한다. 같은 기기의 루프백 검사 후 실제 두 컴퓨터에서도 서로 다른 시점을 선택하고 방 찾기와 참가, 시점 전환 중 이동·공격·정화·포탈 상호작용을 확인한다.
