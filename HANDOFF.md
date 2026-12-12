# 샴푸의 요정 개발 인계

## 버블 저택 v29 · 2026-12-13

작업 브랜치는 `main`의 병합 커밋 `3116aa8`에서 만든 `Beda2`다. 작업 전에 [저장소 규칙](AGENTS.md)과 현재 브랜치를 확인한다. `.loom/`은 로컬 전용이며 Git에서 추적하지 않는다. 현재 환경에는 `loom` 실행 파일이 없다.

싱글·LAN 모두 라운드 중 역할 변경을 제거했다. T·1~4 입력과 경기 중 역할 선택 버튼은 없다. 관전은 `MvpSpectator.cs`로 분리했으며 바이러스 제압·요정 폭탄 피격 등 `KnockOut`에 의한 행동 불가 상태에서만 자동 진입한다. V·메뉴 관전은 제거했다. A/D로 같은 팀 생존자를 순환하고 Tab으로 2D/3D를 전환하며 회복 시 같은 캐릭터로 자동 복귀한다. 팀 생존자가 없으면 전경을 표시한다. LAN에서는 방장이 스턴과 입력 차단을 판정하며 클라이언트 관전 플래그는 없다. 기본 공격은 기존 20초 정화 금지를 유지하므로 관전 조건이 아니다.

v28에서는 2D 방향을 마우스 조준 회전에서 실제 수평 이동 방향으로 변경했다. `MvpFlatAnimation.cs`가 이동 후 위치를 읽어 N·NE·E·SE·S·SW·W·NW를 고르고 원본 웹 v28의 이동/대기 속도와 `0→1→2→1` 프레임을 재생한다. `MvpVirusView.LateUpdate`에서 로컬·봇·LAN 보간 캐릭터를 공통으로 갱신한다. 게임 판정용 조준은 바꾸지 않았다. 상시 금색 선택 원과 둥근 그림자는 제거했고, 상태 효과와 이름표는 유지한다.

v29에서는 미니맵 화살표도 스프라이트와 같은 `MvpFlatAnimation.Direction`을 사용한다. 2D 이동·대기·전술 지도·관전 대상에 동일하게 적용하며, 3D는 카메라 시선 표시를 유지한다.

| 항목 | 위치 또는 설정 |
| --- | --- |
| Unity Hub에서 열 폴더 | `ShampooFairy/` |
| Unity Editor | `6000.7.0f1` |
| 게임 씬 | [PortalHouse.unity](ShampooFairy/Assets/Scenes/PortalHouse.unity) |
| 렌더링 및 입력 | URP `17.7.0`, Input System `6.7.0` |
| 기획과 조작 | [기획서](docs/shampoo_fairy_GDD_v0.3.md) · [플레이 가이드](docs/mvp.md) |

## 2D와 3D를 한 경기에서 사용하기

- 요정은 3D 1인칭, 바이러스는 2D로 시작한다. 직접 고른 시점은 기기에 저장된다. **Tab** 또는 **Esc → 내 시점**으로 전환한다. **C**는 전술 지도다.
- `MvpFirstPerson.cs`와 `MvpLanPlay.cs`는 2D에서 화면 기준, 3D에서 시선 기준으로 이동을 처리한다. `ManorLan.cs`에서 방장이 입력을 받아 판정한다. LAN은 **SFN8**을 사용하므로 방장과 참가자 모두 v29 사용을 권장한다(v27·v28과 통신 형식 동일).
- `MvpVirusView.cs`, `MvpVirusProps.cs`, `MvpVirusArt.cs`, `MvpVirusEffects.cs`는 Unity 씬의 벽·가구 위치, 스킬 입자·광선·물줄기 접촉점과 경기 상태를 읽어 2D에 표시한다. 2D 전용 그림은 [에셋 출처](docs/third-party-assets.md#사용자-제공-자료)에 기록했다.

## 점검과 빌드

Unity의 **Shampoo Fairy → Dimensions**에서 두 시점을 미리 보고 **Validate Shared World**와 **Validate LAN Dimensions**를 실행한다. 결과는 각각 `ShampooFairy/Logs/Dimensions-validation.txt`와 `ShampooFairy/Logs/LAN-dimensions-validation.txt`에 기록된다.

v29 공유 월드 검사 167개(`Dimensions-validation.txt`) 통과. 8방향과 정지 후 방향 유지, 바이러스·요정별 이동/대기 프레임, 조준과 스프라이트 방향 분리, 순간이동·일시 정지, 스턴 관전과 2D/3D 회귀 검사를 포함한다. 추가된 42개 검사는 요정·바이러스 8방향 미니맵, 조준과 독립적인 대기 방향, 전술 지도, 시점 전환, 관전 대상 및 대상 없는 전경을 확인한다. 로그는 `ShampooFairy/Logs/v29-minimap-check.log`다. 직전 v27 전체 게임·LAN 299개 검사는 통과했으며 이번 변경에서는 통신 형식과 게임 판정을 변경하지 않았다. 실제 별도 PC 간 네트워크 환경은 미검증이다.

Windows v29 빌드 성공. 실행 파일은 `ShampooFairy/Builds/Bubble Manor v29 Windows x64/Bubble Manor v29.exe`, 공유용은 `ShampooFairy/Builds/Bubble Manor v29 Windows x64.zip`이다. 실행 안내와 런타임을 포함했다. 빌드 로그는 `ShampooFairy/Logs/v29-build.log`다. 빌드 DLL에 새 애니메이션 코드가 들어 있고 테스트용 `SpectatorVisualProbe`가 제외되었는지 확인했다. 기존 v27·v28 실행 창에는 수정 사항이 반영되지 않는다. 소스와 문서는 `Beda2` 브랜치에서 관리하며 실행 파일·ZIP·검증 로그는 Git 제외 대상이다.

이전 관전 시각 검사에서 발견한 3D 전경 천장 가림 수정도 v28에 포함했다. `MvpFirstPerson.CameraOverview`가 팀원 없는 관전 전경에 전술 지도와 같은 실내 숨김·캐릭터 크기를 적용하고, 팀원이 회복하면 실내를 다시 표시한다. 당시 캡처와 결과는 `ShampooFairy/Logs/spectator-visual/`에 보관한다.

[검증과 빌드 안내](docs/mvp.md#검증)에 Unity 배치 실행과 별도 프로세스 검사 방법을 정리했다. 일반 게임과 LAN 검사용 앱을 구분한다. 같은 기기의 루프백 검사 후 실제 두 컴퓨터에서도 서로 다른 시점을 선택하고 방 찾기와 참가, 시점 전환 중 이동·공격·정화·포탈 상호작용을 확인한다.
