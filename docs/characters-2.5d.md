# 팬텀·냐오닉스: 3D 공간용 2D 캐릭터

`develop_haru2`에서 만든 첫 배치·이동 프로토타입이다. Unity `6000.7.0f1`, 기존 URP와 Input System을 사용한다.

![실제 Unity Play Mode의 두 캐릭터](images/character25d-preview.png)

## 바로 사용하기

1. Unity에서 `Assets/ShampooFairy/Characters/Scenes/Character25D_Demo.unity`를 연다.
2. Play를 누르고 Game 창을 클릭한다.
3. WASD 또는 방향키로 이동한다. Tab은 캐릭터 전환, Q/E는 카메라 회전, 마우스 휠은 확대·축소, R은 시작 위치 복귀다.

다른 3D 씬에는 아래 프리팹을 Hierarchy 또는 바닥 위로 드래그한다.

- `Assets/ShampooFairy/Characters/Prefabs/Phantom25D.prefab`
- `Assets/ShampooFairy/Characters/Prefabs/Nyaonix25D.prefab`

씬에는 `MainCamera` 태그가 붙은 카메라와 **3D Collider**가 있는 바닥이 필요하다. 루트 위치는 캐릭터 발밑 기준이며, 양의 Y가 위쪽이다. 프리팹의 루트 회전은 0, 스케일은 1을 권장한다. 카메라는 지면을 비스듬히 바라보는 구도를 사용한다. 수직 탑뷰에서는 그림이 얇게 보이는 수직 빌보드 방식이다.

프리팹 자체에는 키보드 입력이 없다. 프로젝트의 플레이어 또는 AI에서 이동 입력을 연결한다.

```csharp
using ShampooFairy.Characters;
using UnityEngine;

// 월드 XZ 방향. 대각선 입력은 길이 1로 제한된다.
motor.SetMoveInput(new Vector2(worldDirection.x, worldDirection.z));
// 입력을 해제하거나 제어 대상을 바꿀 때 반드시 정지 입력을 보낸다.
motor.SetMoveInput(Vector2.zero);
```

## 구성

```text
Phantom25D / Nyaonix25D
├─ CharacterController       3D 충돌, 바닥 접촉
├─ CharacterMotor25D         XZ 이동, 중력, 외부 입력 API
├─ Visual
│  ├─ SpriteRenderer         투명 PNG, URP Unlit 소재
│  └─ BillboardCharacterVisual
│                            카메라 Y축 정렬, 좌우 반전, 부유 연출
└─ Contact Shadow            위치를 보여 주는 단순 타원 메시
```

물리 루트는 회전하지 않고 `Visual`만 카메라 방향으로 회전한다. 같은 정렬 레이어와 순서에서 Unity의 거리 기반 투명 정렬을 사용하며, 불투명 3D 장애물은 깊이에 따라 캐릭터를 가린다. 별도 2D Renderer로 교체할 필요가 없다.

이미지의 알파 경계에서 피벗과 픽셀당 단위를 계산해 보이는 캐릭터 높이를 약 2 Unity 단위로 맞췄다. 냐오닉스는 발밑에서 0.16 단위 떠 있다. 이동속도 3, 충돌체 크기, 부유 높이는 **데모용 임시 값**이며 게임 밸런스 확정값이 아니다.

## 기획과의 관계 및 제한

기준 문서는 `shampoo_fairy_GDD_v0.3.md`, 외형 기준은 `assert_referance/aa86f4a3-066b-4e93-bcba-9e1d73ce7949.webp`다. 사용자의 요청에 따라 우선 3D에 2D를 배치하는 구현을 추가했다. GDD 자체는 수정하지 않았다.

- 팬텀·냐오닉스 이름은 참고 이미지의 이름이다. 요정팀·바이러스팀 배정이나 샴푸·린스·비누 역할은 아직 연결하지 않았다.
- 각 캐릭터는 **단일 포즈**다. 좌우 반전과 상하 움직임만 있으며, 참고 이미지의 정식 8방향 이동 프레임은 포함하지 않는다.
- 투명 PNG는 원본을 참고해 다시 생성한 이미지이므로 원본 픽셀을 그대로 잘라낸 결과와는 다르다.
- 그림은 Unlit이므로 주변 조명에 따른 색 변화와 실제 입체 그림자가 없다. 타원형 접지 표시는 평지 데모용이며 경사면을 따라 변형되지 않는다.
- 현재 카메라 하나를 기준으로 하는 방식이다. 분할 화면·다중 카메라는 카메라별 표시 처리가 필요하다.
- 스킬, 감염·정화, HP·용량, 멀티플레이는 포함하지 않는다.

## 에셋 생성과 검증

프리팹과 씬은 실제 `.prefab`/`.unity` 파일로 저장되어 있어 별도 생성 단계를 실행하지 않고 사용할 수 있다.

`Shampoo Fairy > Characters > Create Missing Demo Assets`는 누락된 에셋만 만든다. 기존 프리팹과 씬은 덮어쓰지 않는다. `Validate Assets`는 스크립트·이미지·머티리얼 참조를 검사한다.

검증용 프로젝트 복사본에서 다음을 실행할 수 있다. 두 번째 명령에는 `-quit`을 넣지 않는다. 검증 코드가 Play Mode 검사와 렌더를 마친 뒤 종료한다.

```sh
Unity -batchmode -projectPath <검증용-복사본> \
  -executeMethod ShampooFairy.Characters.Editor.CharacterAssets25D.Build \
  -quit -logFile <생성-로그>

Unity -batchmode -projectPath <검증용-복사본> \
  -executeMethod ShampooFairy.Characters.Editor.Character25DValidation.Run \
  -logFile <검증-로그>
```

검증 항목은 바닥 접촉, 직선·대각선 이동속도, 장애물 충돌, 카메라 회전 후 빌보드 방향, 물리 루트 회전 유지, 실제 씬 렌더다. 검증용 복사본 루트에 `Character25D_Preview.png`를 저장한다.

2026-12-12 검증 결과: Unity 임포트·컴파일·참조 검사와 Play Mode 검사를 통과했다. 같은 시간 동안 직선·대각선 이동 거리는 모두 1.350 단위였다. 장애물에서 정지했고 카메라를 80도 돌린 뒤에도 이미지 방향과 물리 루트가 정상적으로 유지됐다. 최종 검사에서 캐릭터 코드의 컴파일 경고·오류는 없었다. 위 이미지는 일반 카메라가 RenderTexture에 렌더한 실제 프레임이다.

## 이미지 제작 기록

내장 `image_gen`을 사용했고 결과의 알파 채널을 그대로 보존했다. 최종 PNG는 `Assets/ShampooFairy/Characters/Art/Phantom.png`와 `Nyaonix.png`다. 사용한 전체 프롬프트는 `character-art-prompts.json`에 기록했다.
