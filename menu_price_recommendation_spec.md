# 메뉴 가격 추천 기능 — 공식 및 데이터 연동 명세

VR 요식업 시뮬레이션의 "메뉴 가격 추천(↑/↓ 화살표)" 기능 구현을 위한 공식 정리 문서.
구현(Unity/서버 코드)은 별도로 진행하며, 이 문서는 계산 로직과 데이터 소스만 정의한다.

---

## 0. 전체 구조 개요

메뉴 가격은 두 개의 경계값(하한선/상한선) 사이의 "밴드"로 판단한다.

```
원가 하한선(CostFloor)  <=  추천 가격대  <=  소비력 상한선(DemandCeiling)
```

| 현재 판매가(P) 위치 | 추천 결과 |
|---|---|
| P < CostFloor | ↑ 인상 추천 (원가율 초과, 적자 위험) |
| CostFloor ≤ P ≤ DemandCeiling | 적정 (배지 없음 또는 "적정") |
| P > DemandCeiling | ↓ 인하 추천 (지역 평균 대비 고가, 판매 저하 위험) |

---

## 1. 원가 하한선 (CostFloor) — 재료·그람수 기반

### 1.1 재료비 계산

사용자가 메뉴에 재료를 추가하고 그람(g) 단위로 사용량을 지정하면, 재료별 실시간 시세를 조회해 원가를 합산한다.

```
IngredientCost_i = (UnitPrice_i_per_kg / 1000) * GramUsed_i
MenuCost = Σ IngredientCost_i   (i = 1..n, 메뉴에 포함된 재료 수)
```

- `UnitPrice_i_per_kg` : 재료 i의 kg당 시세 (원). 데이터 소스는 §4 참고.
- `GramUsed_i` : 사용자가 UI에서 슬라이더/입력으로 지정한 그람수.

### 1.2 목표 원가율 적용 → 권장 최소가

```
RecommendedMinPrice = MenuCost / TargetFoodCostRatio
```

- `TargetFoodCostRatio` : 기본값 0.30 (30%), 업종/메뉴군별로 조정 가능한 설정값으로 둘 것 (예: 고기류 35%, 면류 28% 등 카테고리별 override 허용).
- `CostFloor = RecommendedMinPrice`

### 1.3 원가율 역산 (현재가 기준, 결과지/계산기 공용)

```
ActualFoodCostRatio = MenuCost / CurrentPrice
```

이 값은 원가율 계산기 팝업에서도 그대로 재사용한다.

---

## 2. 소비력 상한선 (DemandCeiling) — 지역 인구 구조 기반

### 2.1 경제활동인구 가중치 (PurchasingPowerIndex)

읍면동 단위 연령대별 인구 데이터(행정안전부, 이미 연동됨)를 이용해 소비력 가중치를 계산한다.

```
EconActiveRatio = Population(20~59세) / Population(전체)

PurchasingPowerIndex = 1 + α * (EconActiveRatio - BaselineRatio)
```

- `BaselineRatio` : 전국 평균 20~59세 인구 비중 (KOSIS 인구주택총조사 기준값을 상수로 하드코딩하거나, 주기적으로 갱신).
- `α` : 민감도 계수, 기본값 0.5 (튜닝 가능한 파라미터로 분리할 것).
- 결과가 1.0보다 크면 소비력 상회 지역, 1.0보다 작으면 하회 지역.

### 2.2 카테고리 기준가 (CategoryBasePrice)

메뉴 카테고리를 참가격(price.go.kr) 8대 외식 품목 중 하나에 매핑하여 지역별 기준가를 가져온다.

| 참가격 기준 품목 | 매핑 예시 카테고리 |
|---|---|
| 자장면 | 중식면류 |
| 냉면 | 면류(찬) |
| 칼국수 | 면류(온) |
| 비빔밥 | 한식 밥류 |
| 김치찌개백반 | 한식 백반/찌개 |
| 삼겹살(200g 환산) | 고기구이류 |
| 삼계탕 | 탕/보양식 |
| 김밥 | 분식/간편식 |

```
CategoryBasePrice = LookupTable[지역][매핑품목]   // 참가격 원본 값 (원)
```

8대 품목에 없는 세부 메뉴는 KOSIS 외식 세부 39개 품목 소비자물가지수로 보정한다.

```
AdjustedBasePrice = CategoryBasePrice * (KOSIS_Index[세부품목] / KOSIS_Index[매핑기준품목])
```

- `KOSIS_Index[X]` : 통계청 KOSIS 소비자물가지수(품목별) 최신 지수값 (2020=100 기준).
- 매핑기준품목의 KOSIS 지수와 세부품목의 KOSIS 지수 비율로 참가격 절대가를 환산.

### 2.3 소비력 상한선 계산

```
DemandCeiling = AdjustedBasePrice * PurchasingPowerIndex
```

---

## 3. 최종 추천 로직 (Pseudocode)

```python
def recommend_price(current_price, menu_cost, target_food_cost_ratio,
                     econ_active_ratio, baseline_ratio, alpha,
                     category_base_price, kosis_index_target, kosis_index_base):

    cost_floor = menu_cost / target_food_cost_ratio

    purchasing_power_index = 1 + alpha * (econ_active_ratio - baseline_ratio)
    adjusted_base_price = category_base_price * (kosis_index_target / kosis_index_base)
    demand_ceiling = adjusted_base_price * purchasing_power_index

    if current_price < cost_floor:
        return "UP", cost_floor, demand_ceiling, "원가율 초과 위험 — 인상 권장"
    elif current_price > demand_ceiling:
        return "DOWN", cost_floor, demand_ceiling, "지역 평균 대비 고가 — 인하 권장"
    else:
        return "OK", cost_floor, demand_ceiling, "적정 가격대"
```

UI 표시 요소:
- 화살표 배지: UP(↑) / DOWN(↓) / OK
- 근거 텍스트: 원가율(%) 수치, 지역 평균 대비 비율(%) 수치 둘 다 노출
- 원가 하한선 / 소비력 상한선 값도 참고용으로 같이 표시

---

## 4. 데이터 소스 및 API 정리

### 4.1 재료 시세 (원가 계산용)

| 재료군 | API/소스 | 요청 방식 |
|---|---|---|
| 농산물(채소·과일·곡물) | KAMIS Open-API (kamis.or.kr) | `http://www.kamis.or.kr/service/price/xml.do?action=dailyPriceByCategoryList` 등, 인증키+품목코드 필요 |
| 축산물(소·돼지·닭·계란·오리) | 축산물품질평가원 축산물유통정보/경락가격정보 API (data.go.kr) | REST/XML, 인증키 필요 |
| 가금육/계란 | 축산물품질평가원 가금산물 일일거래가격 API (data.go.kr) | REST/XML, 인증키 필요 |

캐싱: Redis에 품목코드 기준 24시간 TTL로 캐싱 (기존 KOSIS 캐싱 구조 재사용).

### 4.2 지역 인구 구조 (소비력 가중치용)

- 행정안전부 주민등록 인구현황(연령별, 읍면동 단위) — **이미 연동 완료**, 기존 파이프라인 그대로 사용.

### 4.3 외식비 기준가 (소비력 상한선용)

| 소스 | 내용 | 갱신주기 |
|---|---|---|
| 한국소비자원 참가격 (price.go.kr) | 8대 외식 메뉴 시·도별 평균가 (냉면, 비빔밥, 김치찌개백반, 자장면, 삼계탕, 칼국수, 김밥, 삼겹살) | 월 |
| 통계청 KOSIS 소비자물가지수(품목별) | 외식 세부 39개 품목 지수, 전국+16개 시·도 | 월 |

- 참가격 데이터는 정식 Open API 제공 여부 재확인 필요 → 없을 경우 월 1회 수동 다운로드 후 DB 적재 방식으로 대체 (실시간성 요구 낮음).
- KOSIS는 공유서비스 Open API(`kosis.kr/openapi/statisticsData.do`) 사용, 회원가입 후 인증키 발급.

---

## 5. 데이터 모델 (참고용 테이블 구조)

```
Ingredient
- id, name, category(농산물/축산물/가금육), kamis_item_code, unit(g/ml)

IngredientPriceCache
- ingredient_id, price_per_kg, source, fetched_at

MenuItem
- id, name, category_mapping(참가격 기준품목), price, target_food_cost_ratio

MenuIngredient
- menu_item_id, ingredient_id, gram_used

RegionEconIndex
- region_code(행정동), econ_active_ratio, updated_at

DineOutBasePrice
- region_code, mapped_item, price, month

KosisPriceIndex
- item_code, item_name, region_code, index_value, month
```

---

## 6. 튜닝 파라미터 (설정으로 분리할 값)

- `TargetFoodCostRatio` (기본 0.30, 카테고리별 override)
- `α` (소비력 가중치 민감도, 기본 0.5)
- `BaselineRatio` (전국 평균 경제활동인구 비중, 주기적 갱신)
