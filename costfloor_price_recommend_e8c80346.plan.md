---
name: CostFloor price recommend
overview: 재료 행 Add/Remove와 사용자가 입력한 그람으로 시세를 조회해 MenuCost·CostFloor를 만들고, 판매가가 하한선보다 낮으면 ↑만 표시합니다. 소비력 상한선·↓·읍면동 연령별 소득은 보류입니다.
todos:
  - id: ingred-rows
    content: 현재 안 되는 AddIngred/RemoveIngred를 동작시키고, 패널 안 여러 행을 그람과 함께 저장. 메뉴별로 전부 합산
    status: in_progress
  - id: price-fetch
    content: IngredientApiClient 실호출(전국)·시세 행 선택·품목 캐시
    status: pending
  - id: costfloor-badge
    content: MenuCost/CostFloor 계산, Cost_Rec_Image에 up.png 교체(하한 미달), 적정 시 숨김. RemoveIngred 왼쪽 원가율 30%
    status: pending
  - id: play-verify
    content: Play에서 그람·시세·↑ 배지·기존 Ingred UI 회귀 확인
    status: pending
isProject: false
---

# 원가 하한선 가격 추천 (↑만)

소비력 상한선(DemandCeiling)은 이후 읍면동×연령대×소득 데이터로 넣을 예정. **이번엔 CostFloor만.** 참가격·KOSIS는 쓰지 않음.

그램은 사용자가 `weight_inputField`에 직접 입력. **정수·소수 모두** (`11`, `11.5`). `float`로 파싱하고 원가는 `시세 × (grams / 100)`이라 소수 그람도 그대로 곱한다. 소수점 구분자는 `.` (필요하면 `,`도 허용). 음수·파싱 실패·빈 칸은 그 행을 원가에서 제외.

```mermaid
flowchart LR
  pick["재료 선택"] --> grams["그람 입력"]
  grams --> api["GET /ingredients/source/itemCd?region=전국"]
  api --> cost["MenuCost 합산"]
  cost --> floor["CostFloor = MenuCost / 0.30"]
  floor --> badge["판매가 P와 비교"]
  badge -->|"P < CostFloor"| up["Cost_Rec_Image up.png"]
  badge -->|"P >= CostFloor"| ok["Cost_Rec_Image 숨김"]
```

재료비는 [ingred_guide.md](ingred_guide.md) 단위를 따름. 명세 kg 공식은 쓰지 않음.

- `원/100g`: `price * (grams / 100)` — 예: 300g → 2931×3 = 8,793원, 11.5g → 2931×0.115
- 계란(`POULTRY`/`egg`, `원/개`): 같은 칸에 적은 숫자를 **개수**로 해석, `price * 개수` (소수 개수도 허용)

시세 줄: `region=전국`. KAMIS는 `상품(도매)` 우선, 없으면 같은 지역의 다른 줄(친환경 브로콜리 261 등).

## 1. 재료 행 Add/Remove + 그람

지금은 `AddIngred_Button` / `RemoveIngred_Button`이 **동작하지 않음**. 메뉴 Add/Remove와 같이 각 `Ingred_Panel` 안에서 `Ingred_Inputs_Panel` 행을 복제·삭제하도록 연결한다.

여러 재료가 되면 **그 패널(그 메뉴)의 모든 유효 행을 합산**해 `MenuCost`로 쓴다. 행을 추가하면 합에 들어가고, 지우면 빠진다. 메뉴가 여러 개면 패널마다 따로 합산한다. 재료선택만 있고 그람이 없거나 시세 실패인 행은 합에서 제외.

[BlockEditorRestaurantProfile.cs](Assets/Scripts/UI/BlockEditor/BlockEditorRestaurantProfile.cs)

- `AddIngred_Button` / `RemoveIngred_Button` 바인딩 (패널당, 복제 시 재연결)
- `RemoveIngred_Button` **왼쪽**에 작은 읽기 전용 문구 **원가율 30%** (입력 아님). 글자 크기는 `ingred_inputField` 캡션 **"재료선택"보다 작게**. 씬 YAML 대량 수정 없이 런타임 TMP.
- 최소 1행, 상한 10행 정도
- 복제 행에도 `FillIngredDropdownsOn` (재료선택 + 115개)
- `weight_inputField`는 `float`(11, 11.5). 비어 있거나 잘못된 값이면 그 행은 원가에 안 넣음. 저장 `grams`도 float.
- 기존 워밍업·블로커·드롭다운 닫기는 유지

저장: `MenuCatalog`에 메뉴별 재료 배열을 붙임 (`displayName`, `source`, `itemCd`, `grams`). 불러오기도 행 수·선택·그람 복원.

## 2. 시세 조회

이미 있는 [IngredientApiClient.cs](Assets/Scripts/Data/Ingredients/IngredientApiClient.cs)를 호출. `IngredientApiClient`를 위저드에 붙이거나 Profile이 생성.

- 재료+그람이 유효해질 때 품목당 1회 (같은 source+itemCd는 캐시)
- 선택 변경·그람 변경은 짧게 디바운스
- UI에서 `Get(source, itemCd, ..., region: "전국")`
- 가격 고르는 헬퍼: `IngredientPricePicker.TryPickNationwide(response, out row)`

## 3. CostFloor + ↑

새 `MenuPriceRecommender` (순수 계산):

- `MenuCost` = 해당 메뉴 Ingred 패널의 **모든 유효 행** 재료비 합 (`Σ price × grams/100` 또는 계란은 개수)
- `CostFloor = MenuCost / 0.30` (곱하기 아님)
  - `0.30`은 **목표 원가율** (`TargetFoodCostRatio`). 재료비가 판매가의 30%를 넘지 않게 하려는 값.
  - 예: MenuCost 8,793원 → 하한 판매가 8,793 / 0.30 = **29,310원**. 판매가가 이보다 낮으면 ↑.
- `P < CostFloor` → UP, 아니면 배지 없음 (상한선 없으니 DOWN 없음)
- 재료가 없거나 시세 실패면 배지 숨김
- **한계:** 카탈로그 115개로 요리의 모든 재료를 못 넣음 → MenuCost·CostFloor는 **입력한 재료만**의 하한. 빠진 양념·기름만큼 실제 원가보다 낮게 나옴. 0.30은 유지하고, 배지는 “입력 재료 기준”으로 해석. 기타 재료비 칸은 이번엔 안 넣음.

메뉴 행 `Inputs_Panel`의 `Cost_Rec_Image`(경로: `NodeCanvas/Left_Panel/Menu_Panel/Scroll_Panel/Scroll_Content_Panel/Inputs_Panel/Cost_Rec_Image`)를 그대로 쓰고, `Image.sprite`만 교체한다. TMP 화살표 라벨은 만들지 않음.

- ↑: [Assets/CaptoneUI/Pannels/up.png](Assets/CaptoneUI/Pannels/up.png)
- ↓: [Assets/CaptoneUI/Pannels/down.png](Assets/CaptoneUI/Pannels/down.png) (이번엔 DemandCeiling 보류라 **안 씀**. 나중에 ↓)
- 적정·재료 없음·시세 실패: 이미지 **비활성**(숨김)
- `P < CostFloor`: `up.png` 넣고 표시
- AddMenu로 복제되는 템플릿 `Inputs_Panel`에 `Cost_Rec_Image`가 있음(에디터에 배치됨). 이름 `Cost_Rec_Image`로 Find. 구현 전 씬 저장이 필요하면 그때 저장.

## 4. 확인

Play: Add/Remove로 재료 여러 개 + 그람(`11`·`11.5`) → 전부 합산한 시세로 CostFloor. 판매가가 하한 아래면 `Cost_Rec_Image`가 up.png, 올리면 숨김. Ingred 패널 Remove 왼쪽에 원가율 30% 표시. 기존 Ingred 열기/닫기·목록은 그대로.

보류: DemandCeiling, ↓, 참가격/KOSIS, 읍면동 소득, 카테고리별 원가율 override.