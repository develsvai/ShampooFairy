# 버블 저택의 참고 자료와 에셋

2026-12-13 기준. 2D 시점용 그림은 `ShampooFairy/Assets/MVP/Resources/Virus2D`에, 외부 시각 에셋은 `ShampooFairy/Assets/ThirdParty`에, 게임에서 재생하는 오디오는 `ShampooFairy/Assets/MVP/Resources/ManorSound`에 보관한다.

## 게임 오디오

- 배경음은 사용자가 제공한 DJARTMUSIC의 `djartmusic-foolx27s-day-every-day-humorous-funny-comical-317237.mp3`를 `FoolsDay.mp3`로 저장했다. 전체 곡을 반복한다. 아래 CC0 표시는 효과음 원본에만 적용한다. 배경음의 별도 배포 조건은 확인하지 않았다.
- [rubberduck의 물·슬라임 효과음](https://opengameart.org/content/40-cc0-water-splash-slime-sfx)에서 물줄기, 물방울, 거품, 감염체 소리를 골랐다.
- [rubberduck의 80 CC0 RPG SFX](https://opengameart.org/content/80-cc0-rpg-sfx)와 [100 CC0 SFX](https://opengameart.org/content/100-cc0-sfx)에서 나무, 스프링, 잠금 장치, 충격, 마법과 보석 소리를 사용했다.
- [Kenney의 Interface Sounds](https://opengameart.org/content/interface-sounds)에서 클릭, 선택, 확인, 유리와 높낮이가 바뀌는 소리를 사용했다.
- 위 효과음 팩은 [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)으로 공개됐다. 필요한 구간을 잘라 음높이와 크기를 조정하고 직접 합성한 음과 섞어 게임용 모노 WAV 33개를 만들었다. [재생 코드](../ShampooFairy/Assets/MVP/Scripts/ManorSound.cs)와 [동작별 연결](../ShampooFairy/Assets/MVP/Scripts/MvpSound.cs)을 참고한다.

## 정화 물줄기

v17의 정화 효과에 [vinish.dev의 Waterfall Loop와 Water Splash](https://vinish.dev/free-vfx/water-splashes-and-ripples)를 사용했다. [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)으로 공개된 2048×2048 PNG 두 장은 [Vinish 폴더](../ShampooFairy/Assets/ThirdParty/Vinish)에 원본으로 보관한다. 분사 셰이더가 64개 프레임을 선택해 흐름과 충돌 위치에 맞게 자르고 형태와 색을 바꾸며 물방울과 합성한다. 게임 홈과 배포본에 출처를 표기한다.

## 사용자 제공 자료

2026-12-13에 제공받은 `furniture-layout(1).js`에서 버전과 가구 180개의 [JSON 데이터](../ShampooFairy/Assets/MVP/Editor/FurnitureLayout.json)를 추출했다. Unity 에디터에서 이를 읽어 가구를 배치하고 플레이어는 생성된 씬을 사용한다.

2026-12-13 차원 실험에서는 사용자 지정 `Downloads/cartoon-manor-v28/assets`의 `fairy.png`, `phantom.png`, 포탈 2장, 감염체 앞면, 보급품 2장, 가구 방향 시트 17장을 `Assets/MVP/Resources/Virus2D`에 원본 그대로 복사했다. `furniture-direction-data.js`의 픽셀 영역을 `MvpVirusArt.cs`에 기록해 런타임에 잘라 표시한다. 원본 웹 폴더는 수정하지 않았다. 2D 바닥과 벽은 Unity의 방 배치 및 충돌체를 바탕으로 그리며 v28의 배경 이미지나 서버 코드는 포함하지 않는다.

v14에서는 [FairyModels](FairyModels.md) 중 Phantom, Fuzzy, PoisonVial, Shampoo, PortalActive, PortalInactive를 [게임 역할에 연결](mvp.md#캐릭터와-보급품-포탈)했다. 원본 메시, Storybook 재질과 팔레트를 사용한다. 요정은 기존 고양이 모델을 유지한다.

v13부터 [가구 17종](Furniture.md)은 프로젝트의 `ShampooFairy/Assets/FairyFurniture/Prefabs`를 직접 사용한다. 원본 프리팹과 재질을 유지하고 [방별 배치](mvp.md#가구-배치)를 씬에 저장했다.

`cartoon-manor-v8.zip`과 `cartoon-manor-v10.zip`의 `map-layout.json`, 평면도, 캐릭터 시트와 포탈 동작을 참고했다. 회랑과 방 연결은 [MvpManor.cs](../ShampooFairy/Assets/MVP/Scripts/MvpManor.cs)와 [MvpBuilder.cs](../ShampooFairy/Assets/MVP/Editor/MvpBuilder.cs)에 3D 격자로 재구성했다. 모서리와 문 너비, 욕실 크기, 보급 위치는 플레이에 맞춰 조정했다. 사용자 ZIP, 자바스크립트, 스프라이트는 배포 파일에 복사하지 않았다. 제공 자료의 별도 배포 권리는 확인하지 않았다.

## 가구와 거실

- [Kenney Furniture Kit](https://kenney.nl/assets/furniture-kit) 2.0은 Kenney가 [CC0](https://creativecommons.org/publicdomain/zero/1.0/)로 공개했다. [보관용 ZIP](https://github.com/WaviestSun/atelier-packs/releases/download/packs-2/kenney_furniture-kit.zip)에서 FBX와 [원본 라이선스](../ShampooFairy/Assets/ThirdParty/KenneyFurniture/License.txt)를 가져왔다. `KenneyFurniture/Models`에 있는 가구를 방 크기에 맞춰 배치하고 URP 재질과 충돌 영역을 붙였다.
- [Innerscene Low poly living room](https://www.innerscene.com/tools/library/3d-parts/low-poly-living-room-unity-scene-with-assets-folder-unity-in-8a48f313)은 Kenney 모델로 구성한 CC0 Unity 예제다. v12까지 서관 응접실에 이 예제의 가구 배치를 사용했다. v13에서는 FairyFurniture 소파와 안락의자 중심으로 다시 배치했다.

| 원본 압축 파일 | SHA-256 |
| --- | --- |
| Kenney Furniture Kit 2.0 | `e67652d0932cee41683f74711c03d3e192a2af9979ef8e6b237711f5482d46b0` |
| Innerscene Living Room | `3034355cb1590a5c83e3855dd07e10b373736c1d030e013b6299f56f0b84fedb` |

## 직접 만든 표현

바닥 무늬, 창문과 그림, 조명, 보급병, 고양이 요정과 팬텀, 감염체, 포탈, 오염 웅덩이는 Unity 코드로 생성한다. 한글 UI는 실행 환경의 시스템 글꼴을 검색한다. 글꼴 파일을 번들에 포함하지 않았다.
