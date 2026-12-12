# 요정과 포탈 모델 7종

Unity URP에서 `Assets/FairyModels/Prefabs`의 원하는 프리팹을 씬으로 드래그한다. 정면은 로컬 -Z, 바닥은 Y=0이다. 원본에 실측 크기가 없어 비율을 추정했다.

- Fairy, Phantom, Fuzzy는 한 자세로 만든 정적 캐릭터다. 리깅과 애니메이션은 포함하지 않는다.
- PoisonVial과 Shampoo는 불투명한 소품이며 해골과 거품도 메시로 표현했다.
- PortalActive와 PortalInactive는 같은 위치에 교체해서 쓴다. 두 모델의 BoxCollider는 트리거이며 상태 전환과 이동 처리는 게임 로직에서 연결해야 한다.
- 나머지 다섯 모델은 일반 BoxCollider를 사용한다. 이미 충돌체가 있는 오브젝트 아래에 넣을 때는 중복 여부를 확인한다.

[미리보기](../output/FairyModels.png) · [텍스처를 내장한 GLB 7개](../output/FairyModels-GLB.zip)

[페어리 수정본과 팬텀·퍼지 크기 비교](../output/FairyComparison.png)

페어리는 원본 다섯 번째 줄의 꽃 장식과 길게 이어지는 꼬리를 참고했다. 팬텀과 퍼지는 같은 배율로 표시했다. 기본 스케일에서 퍼지는 높이 0.668, 폭 0.663 유닛이고 팬텀은 높이 1.089, 폭 1.044 유닛이다.
