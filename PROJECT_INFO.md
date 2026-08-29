# Block-Block — PROJECT_INFO

Unity 프로젝트. 위저드(`BlockEditorWizard`)로 시뮬레이션 설정을 만들고 `WizardSimulationCompiler`가 `CommandData` JSON으로 컴파일한다. VCS는 Unity Version Control 우선(Git 커밋은 요청 시에만).

계획서·에이전트 응답은 한글로 작성한다.

---

## 루트 파일

| 파일 | 역할 |
|------|------|
| `AGENTS.md` | AI 에이전트용 Unity 작업 가이드 |
| `ignore.conf` | Unity Version Control(Plastic) 무시 목록 |
| `Block-Block.slnx` | IDE 솔루션(여러 `.csproj` 묶음) |
| `PROJECT_INFO.md` | 본 프로젝트 작업·구조 메모 |

루트에 두었던 `fix*.py`, `recovered*`, SRP CommandBuffer 생성 `.cs`는 삭제함(일회성 패치·복구·패키지 생성 잔여물).

---

## 위저드 단계 (현재 5페이지)

0. 전체 손님 설정
1. 자동 착석 설정
2. 메뉴 주문 설정
3. 서빙 및 식사 설정
4. 돌발상황 설정

제거됨:

- 「음식 조리 설정」(구 4/7) — CookFood 최소·최대 UI. 컴파일 시 5~10초 고정.
- 「기다리기 설정」(구 5/6) — 전역 `Wait` 블록. 위저드 컴파일에서 삭제(노드 에디터 `Wait`는 유지).

---

## 손님·보정치

- 소스 모드: 기본 / 핵심고객층(20~50대) / 직접선택
- Prefs: `WizardGuestSourceMode`, `WizardGuestCorrectionFlags`, `WizardBaseGuestCount`, `WizardManualGuestCount` 등
- **시간대** (1페이지 팝업):
  - **종일** 단독 선택
  - **아침·점심·저녁·심야** 복수 선택(최대 3개, 최소 1개; 종일과 동시 불가)
  - 종일 ×1; 개별 슬롯은 `(가중치/4)`를 **합산**해 한 배율로 적용
- 요일: 평일 / 주말 (하나만, 해제 가능)
- 외식률: 토글, 배율 자리표시 ×1
- **날씨** (기본 손님수 팝업):
  - 맑음×1.00 / 비×0.85 / 폭우×0.70 / 폭염×0.70 / 폭설×0.70
  - 맑음·비·폭우·폭설: 스크롤 패널 안 **세로 일렬**, 상호배타
  - 폭염: 스크롤 밖, 맑음/비/폭우와 병행 가능·폭설과는 불가
  - 외식률: 폭염 **아래** 고정
  - 버튼 위 마우스 휠: `ScrollRectWheelRelay`로 ScrollRect에 전달

핵심: `PopulationGuestCalculator.cs`, `BlockEditorWizardPanel.ShowBaseGuestSourcePanel` / `ShowTimeSlotPanel`

---

## 메뉴·조리·식사

- 등록 메뉴 복수 선택: `전체` ↔ 개별 상호배타. Prefs `WizardSelectedMenus` (`*` 또는 CSV)
- 메뉴별 조리시간: `WizardMenuCookTimesJson` + `WizardCookTimeCompress` (선택 메뉴만 표시)
- 메뉴별 식사시간(페이지 3): `WizardMenuEatTimesJson` (초, 1~120, 기본 5)
- 런타임: `CommandData.menuEatTimes` → `FoodOrderUnit.eatDuration`
  - 테이블 식사 대기는 `max(eatDuration)`, 전부 0이면 `tableEatingDuration`

---

## 컴파일·마이그레이션

파일: `WizardSimulationCompiler.cs`

명령 순서(대략): GuestArrival → SeatGuest → GuestOrder → CookFood → ServeAndEat → FoodComplaint (`Wait` 없음)

Prefs 재배치(각 1회):

- `MigratePrefsAfterRemovingCookFoodStep` — `WizardStepLayout_NoCookFoodPage_v1`
- `MigratePrefsAfterRemovingWaitStep` — `WizardStepLayout_NoWaitPage_v1` (돌발 S5→S4)

`BuildIfNeeded` / `CompileToJson`에서 둘 다 호출.

참고: `GuestArrival`은 `StartCoroutine`으로 병렬 실행. 「다음 팀 최대 간격」은 팀 입장 간격이고, 제거된 위저드 `Wait`와는 무관하다.

---

## 주요 Prefs 키

| 키 | 용도 |
|----|------|
| `WizardSelectedMenus` | 메뉴 선택 (`*`=전체) |
| `WizardMenuCookTimesJson` | 메뉴별 조리(분) |
| `WizardCookTimeCompress` | 시간압축(1분=1초) |
| `WizardMenuEatTimesJson` | 메뉴별 식사(초) |
| `WizardGuestCorrectionFlags` | 시간대·요일·날씨·외식 등 |
| `RestaurantWizard_S{step}_R{row}(_Value)` | 단계별 행 선택 |

---

## 주요 파일

- `Assets/Scripts/UI/BlockEditor/BlockEditorWizardPanel.cs`
- `Assets/Scripts/Data/Compiler/WizardSimulationCompiler.cs`
- `Assets/Scripts/Data/Compiler/CommandData.cs`
- `Assets/Scripts/Data/Population/PopulationGuestCalculator.cs`
- `Assets/Scripts/Simulation/TableOrderData.cs`
- `Assets/Scripts/UI/SimulationRunner/SimulationRunner.CompressedBlocks.cs`
- `Assets/Scripts/UI/SimulationRunner/SimulationRunner.TableOrders.cs`

---

## UI/폰트 메모

- 화살표·체크 등: Liberation 호환을 위해 `→` → `->`, `✓` → `*` 등 ASCII 대체 사용.
