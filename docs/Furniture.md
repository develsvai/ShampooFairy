# 가구 17종

Unity 6000.7 URP에서 `Assets/FairyFurniture/Prefabs`의 프리팹을 Hierarchy로 드래그한다. 로컬 Y=0이 바닥이며 정면은 -Z다. 크기는 원본 그림에 실측 정보가 없어 1 유닛을 1m로 보고 추정했다.

각 프리팹은 단일 메시와 전체 외곽을 감싸는 BoxCollider를 사용한다. 의자 아래나 욕조 안쪽도 충돌 범위에 포함된다. 서랍과 문은 고정돼 있다. 색상은 FairyWood 재질과 Palette.png를 공유한다.

[모델 미리보기](../output/Furniture17.png) · [개별 GLB 17개](../output/Furniture17-GLB.zip)

GLB는 색상표를 내장하며 Unity 충돌체는 포함하지 않는다.
