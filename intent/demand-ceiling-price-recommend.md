# Intent: 소비력 상한선(DemandCeiling) 가격 인하 추천

Author: Block-Block. Status: draft.

## Problem

메뉴 판매가가 지역·고객층 대비 너무 높을 때 인하 신호(↓)가 없다. 지금은 원가 하한선(CostFloor) 미달 시에만 ↑를 보여 주고, `down.png`와 DemandCeiling은 보류 상태다.

## Proposed outcome

선택한 지역·핵심고객층 기준으로 소비력 상한선(DemandCeiling)을 구하고, 판매가 `P`가 상한을 넘으면 메뉴 행에 ↓ 추천을 표시한다. CostFloor ≤ P ≤ DemandCeiling이면 적정(배지 없음 또는 기존과 동일).

## Affected users and systems

- 사용자: 블록 에디터에서 메뉴 가격을 잡는 플레이어/운영자
- UI: `Cost_Rec_Image`, `down.png` (`CostRecIcons`)
- 로직: `MenuPriceRecommender` 및 인구·소득 연동(읍면동×연령대×소득 — 상세는 이후 spec)
- 문서: `menu_price_recommendation_spec.md` DemandCeiling 절, `PROJECT_INFO.md` 알려진 문제

## Constraints

- CostFloor(↑) 기존 동작은 유지한다.
- 참가격·KOSIS를 DemandCeiling 데이터 소스로 쓰지 않는 방향은 기존 합의를 따르되, Open questions에서 최종 소스를 확정한다.
- 구현 세부(공식·API·캐시)는 이 문서에 넣지 않고 accepted 이후 spec/plan에서 정한다.

## Open questions

- 읍면동×연령대×소득 데이터 소스와 API 경로를 무엇으로 쓸지.
- 핵심고객층 가중을 DemandCeiling에 어떻게 넣을지.
- ↓ 배지와 ↑가 동시에 나올 수 있는 경계(데이터 오류·극단값)를 어떻게 처리할지.
