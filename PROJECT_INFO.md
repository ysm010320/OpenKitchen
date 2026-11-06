# Block-Block — PROJECT_INFO

Unity 프로젝트. 위저드(`BlockEditorWizard`)로 시뮬레이션 설정을 만들고 `WizardSimulationCompiler`가 `CommandData` JSON으로 컴파일한다. VCS는 Unity Version Control 우선(Git 커밋은 요청 시에만).

계획서·에이전트 응답은 한글로 작성한다.

---

## 진행 상황 (2026-11-06)

키 없는 API 조회, 새 지역 목록, 위저드 드롭다운, 메인메뉴 화면 버그를 정리했다. 코드·씬은 Unity VCS에 **아직 체크인하지 않았다**(체크인 범위 결정 대기). 값은 Play 모드 기록으로 확인했고, 실제 마우스 조작·돌아가기 버튼·Quest 기기는 사용자 확인이 남았다.

### API 키 (완료)

조회 API는 키 없이 일반 사용자로 호출한다(`광성/unity_team/문서/API_사용가이드_유니티팀.md`).

| 영역 | 내용 |
|------|------|
| **검사** | `ApiConfigLoader`는 `baseUrl`만 검사. 키가 비어도 오류 아님 |
| **헤더** | `PopulationApiClient`·`IngredientApiClient`는 키가 있을 때만 `x-api-key` 전송 |
| **주의** | `ApiConfig.txt` 작업본의 키가 비어 있다. 이 파일을 체크인할 때는 `ApiConfigLoader.cs`도 함께 올려야 한다 |

### 지역 목록 교체 (완료)

`dongCodeMap.json` **3627 → 3619**. 시도 16개. 옛 지역을 위한 예외 코드는 두지 않는다. 저장 프로젝트 3개는 모두 새 지역 기준이라 지운 것은 없다.

| 변경 | 내용 |
|------|------|
| **광주+전남** | `전남광주통합특별시` 419개로 통합, 코드 전부 변경 |
| **인천** | 중구·동구·서구 → 제물포구·영종구·서해구·검단구 |
| **이름·코드 변경** | 달성 구지면 → 구지읍, 안양8동 → 명학동, 안양9동 → 병목안동 |
| **제외** | 철원 근동·원동·원남·임남면, 고성 수동면, 혁신도시·성본산단 출장소 3곳, 화순읍민원출장소 |
| **추가** | 세종 집현동 |

세종은 시/군/구가 `null`이다(전국에서 세종 25개뿐). `PopulationRegionDatabase.HasSigungu(시도)`로 구분해 시/군/구 없이 읍/면/동을 보여 준다.

### 손님 수·기본 손님수 탭 (완료)

| 모드 | 단위 | 범위 |
|------|------|------|
| 기본·핵심고객층 | 명 | 5–1000 |
| 직접선택 | 명 | 5–100 (`ManualGuestsUpperBound`) |
| 매출기반 (`SourceModeSales`) | 팀 | 기본 모드와 같은 값 |

- **매출기반 탭은 아직 기능이 없다.** 숫자는 기본 모드 계산이고 화면 단위만 팀이다. 시뮬레이션은 그 수만큼 사람을 스폰하고 결과 화면도 명이다.
- 음식점 수가 0이어도 최종 손님은 5명이다(기본 손님 표시는 0).
- 음식점 수가 추정치(`restaurantCountEstimated`)면 안내 칸에 `가맹점 N개 (추정치)`로 표시하고 프로젝트에 저장한다(`RestaurantCountEstimated`). 계산은 그대로다.

### 위저드 드롭다운 (완료)

씬의 드롭다운 4개(지역 3, 재료 1)를 `LocationTMPDropdown`으로 바꿨다.

| 영역 | 내용 |
|------|------|
| **라벨** | 값을 고르기 전(`value = -1`)에는 첫 항목 대신 `시/도`·`시/군/구`·`읍/면/동` 표시. TMP `placeholder`를 런타임에 붙인다 |
| **연쇄 선택** | 상위를 바꾸면 하위는 라벨로 돌아간다. 읍/면/동까지 골라야 인구를 조회한다 |
| **열림** | 한 번에 하나. 바깥을 누르거나 같은 버튼을 다시 누르면 닫힘. 목록 안 클릭(스크롤바 포함)은 닫지 않음 |
| **글자** | 닫힌 칸은 13–19 자동 크기, 13에서도 넘치면 말줄임. 목록은 14 고정, 넘치면 말줄임 |
| **호버** | 잘린 이름 위에 0.35초 올리면 전체 이름 표시 (`DropdownHoverTooltip`) |
| **스크롤** | 열 때 선택 항목이 가운데 오도록 이동. 끝쪽은 끝에서 멈춤 |

주의: 목록 글자 영역(17)이 한 줄 높이(20.28)보다 낮으면 말줄임 모드에서 글자가 전부 사라진다. `EnsureItemTextFitsLine`이 높이를 맞춘다.

### 메인메뉴 화면 (완료)

위저드에서 돌아가면 메뉴가 작아지고 배경이 겹치고, 잠깐 삐뚤게 보이던 문제.

| 원인 | 수정 |
|------|------|
| 위저드에서 XR이 켜져 있어, 돌아온 뒤 2프레임이 XR 시점으로 그려지고 FOV 99가 남음. XR 종료에 약 4.8초(에디터 1회 측정) 동안 멈춰서 눈에 띔 | **메인메뉴·위저드는 XR을 쓰지 않는다.** 씬 로드 즉시 첫 화면 전에 끈다(`HybridVRUIBootstrap.StopXrIfDesktopScene`). 그 외 씬에 들어갈 때 켠다 |
| 코드가 만드는 `GeneratedRestaurantBackground`가 씬의 `RestaurantBackground`와 겹침. 같은 이미지를 가로로 늘려 양옆으로 드러남 (cs:51부터 존재) | 생성 코드 삭제. 씬 배경 1792×1008만 사용 |

결과: 돌아가기 후 첫 프레임부터 FOV 60, 첫 화면까지 약 0.76초. 위저드는 Quest 조작 불가(PC 전용 전제). 시뮬레이션은 로드 후 XR이 켜지며 처음 3프레임은 일반 화면으로 그려진다.

### 블록 에디터 (일부)

`BlockEditor.unity`를 `Assets/Legacy/BlockEditor/`로 옮기고 빌드 목록에서 뺐다. 스크립트는 옮기지 않았다. `NodeWorkspaceManager`·`RunButton`·`TestSpawner`·`TMPUIRuntimeConverter`가 아직 위저드 씬에 붙어 있고, `BlockEditorWizardPanel`·`BlockEditorRestaurantProfile`·`FoodComplaintBlock`이 코드로 참조한다.

### 결정·작업 대기

- **체크인 범위:** 이 작업분만 골라야 한다. 폰트·`MainMenu.unity`·`VRSimulationScene.unity`·`manifest.json` 등 다른 변경이 같은 목록에 있다.
- **최소 손님 수:** 5명 고정 대신 선택한 최소 팀 크기로 맞출지. 남은 인원이 최소 팀 크기보다 적으면 지금은 선택하지 않은 크기의 팀이 생긴다.
- **블록 에디터 정리:** 위저드 씬 컴포넌트 제거 → 코드 참조 정리 → 스크립트·프리팹 이동 순서.
- **옛 데이터 관리 코드 정리:** Prefs 마이그레이션, `Option A` 필터, HTTP 대체 요청 등 후보를 검토한다.
- **로컬 DB·손님 모델:** `광성/unity_team` 코드는 타입이 충돌해 통째로 넣을 수 없다(`IngredientResponse`, `ApiConfig`). `sqlite-net-pcl` 설치도 필요. 손님 모델(`/customers`)을 쓰면 단위가 팀이라 시뮬레이션과 맞춰야 한다.
- **대전 시간·요일:** 운영시간과 월–일 선택은 아직 손님 수에 안 들어간다. 전국으로 구현 예정, 보류 중.
- **빌드 비율:** 16:9 고정 미설정. 약 1.85:1보다 넓으면 메뉴 양옆에 하늘이 보인다.
- **빌드 시 API 키:** 빌드 전 클라이언트 키 교체 여부를 확인한다.

코드: `ApiConfigLoader.cs`, `PopulationApiClient.cs`, `IngredientApiClient.cs`, `BlockEditorPopulationConnector.cs`, `PopulationRegionDatabase.cs`, `PopulationGuestCalculator.cs`, `WizardSimulationCompiler.cs`, `BlockEditorWizardPanel.cs`, `BlockEditorProjectStorage.cs`, `LocationTMPDropdown.cs`, `DropdownHoverTooltip.cs`, `HybridVRUIBootstrap.cs`, `NewGameCreator.cs`, `MainMenuManager.cs`, `BlockEditorWizard.unity`.

---

## 진행 상황 (2026-10-20)

프리셋 줄의 지역 정보가 안 보이던 버그와, 그 아래 생기던 큰 공백을 고쳤다. 원가율 탭 알림이 재료 선택 직후 글이 겹치던 문제도 고쳤다. 그 전날(2026-10-19)에는 시나리오명 라벨·글자수와 한글 Backspace 예외(`/main` **cs:127–129**)를 반영했다.

### 원가율 알림 행 겹침 (완료)

재료를 고른 뒤 원가율 탭을 처음 열면 빨간 가격 알림과 파란 원가율 안내 글이 겹쳤다. 슬라이더를 움직이면 정상으로 보였고, 재료 탭에서 고를 때만 깨졌다.

| 영역 | 내용 |
|------|------|
| **원인** | `CreateAlertRow`가 `GetPreferredValues`로 행 `preferredHeight`를 한 번 재서 고정한다. 원가율 페이지는 `SetActive(false)`로 꺼 둔 채 재료 선택 시 알림 행을 만들기 때문에, 꺼진 TMP 측정값이 거의 0 → `Max(22, …)`로 **두 행 모두 높이 22**에 고정된다. 탭만 열어도 고정을 풀지 않아 겹침이 남는다. |
| **수정** | 수동 측정·행/텍스트 `preferredHeight` 고정을 없앰. 아이콘 슬롯만 `minHeight`/`preferredHeight` 22로 한 줄 최소 높이를 보장. `ShowIngredTab(Cost)`에서 `IngredAlertList`에 `RebuildAlertList`를 호출해 탭이 켜질 때 레이아웃이 실제 너비로 높이를 잡게 함. |
| **관련** | 프리셋 Detail이 비활성 컨테이너에서 `Ellipsis`로 안 그려지던 것(아래)과 같은 「꺼진 UI에서 측정/오버플로」 계열. |

코드: `BlockEditorRestaurantProfile.cs` (`CreateAlertRow`, `ShowIngredTab`).

### 프리셋 지역정보 미표시 (완료)

`PresetFields`는 아코디언이 닫힌(비활성) 상태로 시작하는데, 이 상태에서 만든 텍스트에 `TextOverflowModes.Ellipsis`를 쓰면 TMP가 폭을 제대로 재지 못해 글자를 아예 안 그리는 버그가 있었다. 한 번 이렇게 되면 나중에 칸이 열려도 복구되지 않는다. 불러오기 목록(`MainMenuManager`)은 같은 `Ellipsis`를 써도 문제없는데, 그 목록은 이미 열린 상태에서 줄을 만들기 때문이다.

| 영역 | 내용 |
|------|------|
| **원인** | `AccordionController.NewPresetText`가 비활성 컨테이너에서 `Ellipsis` 모드로 Detail(지역) 텍스트를 생성 — TMP가 글자를 그리지 않음. `mesh.vertexCount`·`textBounds`는 이 버그를 가리지 못하는 신뢰할 수 없는 지표였음(실제 화면 스크린샷으로만 확인 가능) |
| **수정** | `overflowMode`를 `Ellipsis` → `Overflow`로 변경 |
| **검증** | Play 모드에서 실제 버튼 클릭과 같은 타이밍으로 프리셋을 열어 이름·지역 텍스트가 함께 정상 표시됨을 스크린샷으로 확인 |

### MeasureContentHeight 방어 보강 (완료)

`AccordionController.MeasureContentHeight`가 `LayoutElement`가 없는 자식(장식용 `SkinBorder` 등)을 높이 계산에서 확실히 제외하도록 조건을 `element == null || element.ignoreLayout`로 보강(기존에도 `SkinBorder`는 `ignoreLayout=true`라 실제 동작 차이는 없음, 추후 비슷한 장식 자식에 대한 방어). 실제 버튼 클릭 타이밍으로 검증한 프리셋 칸 높이는 패딩 38 + 행 64 = **102px**로 공백 없이 정확함.

코드: `AccordionController.cs`.

---

## 진행 상황 (2026-10-19)

새 식당 만들기 입력 라벨을 「시나리오명」으로 바꾸고 글자 수 한도를 올렸다. 한글 이름 칸 Backspace 예외는 공식 ugui 임베드로 고쳤다. 워크스페이스 tip은 `/main`(**cs:129**).

### 시나리오명 라벨·글자수 (완료)

「새 식당 만들기」 줄의 「식당 이름」을 **시나리오명**으로 바꿨다. 헤더 「새 식당 만들기」·저장 키(`ProjectName`)는 그대로.

| 영역 | 내용 |
|------|------|
| **라벨** | `MainMenu.unity`·`PF_Screen_NewGamePanel` → 「시나리오명」 |
| **플레이스홀더** | 「시나리오명을 입력해 주세요」 |
| **글자 수** | 씬 `TMP_InputField.m_CharacterLimit` 10 → **50**. 이후 IME 가드(`ApplyScenarioNameInputGuard`)가 런타임에 `characterLimit = 0`(무제한)으로 덮는다 — Backspace 예외 대응 유지. |
| **사용법·셋업** | `BlockEditorHelpContentSetup`·씬 사용법 STEP·`BlockEditorAccordionSetup` 플레이스홀더·`NewGameCreator` 라벨 매칭을 「시나리오명」에 맞춤 |

코드: `MainMenu.unity`, `PF_Screen_NewGamePanel.prefab`, `NewGameCreator.cs`, `BlockEditorAccordionSetup.cs`, `BlockEditorHelpContentSetup.cs`.

### 한글 IME + TMP Backspace 예외 (완료, **cs:127–129**)

블록 에디터·메인메뉴 시나리오명 등 한글이 들어가는 TMP 입력칸에서 `밥` 입력 후 Backspace 시 `IndexOutOfRangeException` / `ArgumentOutOfRangeException`이 나고, Error Pause로 Play가 멈췄다. 남은 IME 조합이 다음 칸에 「밥」처럼 붙는 현상도 같은 흐름이다.

| 영역 | 내용 |
|------|------|
| **원인** | Windows 한글 조합(`Input.compositionString`)은 저장 문자열 `m_Text`에 없고 화면에만 붙는다. TMP 커서는 읽을 때 조합 길이를 더하는데, `Backspace`/`DeleteKey`는 그 위치로 `m_Text`를 잘라 인덱스가 문자열 밖으로 나감. `characterLimit`·`richText`·`isRichTextEditingAllowed`만으로는 이 식이 바뀌지 않음. 예전 메뉴명 11자 제한은 별도 악화 요인(이미 이름 칸은 0). |
| **시도 후 철회** | 시나리오명에서 키를 가로채는 `OnUpdateSelected`는 한글 입력·Backspace가 안 먹어 제거. 이름 칸 전용 서브클래스도 쓰지 않음. |
| **수정** | `Library` 캐시가 아니라 `Packages/com.unity.ugui`(2.0.0)로 임베드. `TMP_InputField.Backspace`·`DeleteKey`: 조합 중이면 저장 문자열을 안 지움(IME가 지움). 조합이 없으면 저장 문자열 길이 안에서만 1글자(서로게이트 2칸) 삭제. `textInfo` 길이가 저장 문자열보다 길면 그 값을 쓰지 않음. |
| **매니페스트** | `Packages/manifest.json` → `"com.unity.ugui": "file:com.unity.ugui"`, `packages-lock.json` source `embedded`. 폴더만 두고 매니페스트를 안 바꾸면 Unity가 캐시 BuiltIn을 계속 씀. |
| **체크인** | **cs:127** 패키지 폴더, **cs:128** 소스 파일, **cs:129** manifest·lock. |
| **검증** | MainMenu Play, 시나리오명에 `밥` 입력 후 Backspace → 글자 삭제, 예외·일시정지 없음. |

코드: `Packages/com.unity.ugui/Runtime/TMP/TMP_InputField.cs`, `Packages/manifest.json`, `Packages/packages-lock.json`. 시나리오명 가드(`NewGameCreator.ApplyScenarioNameInputGuard`: limit 0·richText 끔·`onFocusSelectAll` 끔·`isRichTextEditingAllowed` 켬)는 유지.

---

## 진행 상황 (2026-10-18)

메인 메뉴 가운데 줄과 모서리 버튼을 정리했다. 새로 만들기·불러오기 닫기는 40×40으로 맞췄다. 요일은 시간대처럼 패널로만 고른다. 메뉴 개수 상한 5는 없앴다. 메뉴판에 업종, 재료 창에 모델 빈 탭을 넣었다.

### 메인 메뉴 버튼 (완료)

가운데는 `Footer` 세로 줄. 헤더에는 사용법(오른쪽)·설정(왼쪽).

| 자리 | 버튼 | 색·크기 | 동작 |
|------|------|---------|------|
| Footer 1 | 새로 만들기 | 파랑, 210×56 | 새 식당 패널 |
| Footer 2 | 불러오기 | 흰색, 210×56 | 저장된 식당 목록 |
| Footer 3 | 이어서 진행 | 흰색, 210×56 | 마지막 시뮬레이션 |
| Footer 4 | 종료 | 빨강, 210×56 | 종료 |
| Header 왼쪽 | 설정 | 흰색, 예전 모서리 크기 | 제목만 있는 빈 창. 닫기만 |
| Header 오른쪽 | 사용법 | 흰색, 예전 모서리 크기 | 사용법 창 |

Footer는 화면 가운데에서 80px 아래, 간격 24, 높이 296. 글자는 전부 24. 그림자는 UI Shadow. 새로 만들기만 그림자 알파 0.28, 나머지는 0.16. 설정 `Button_Settings`는 프리팹에 있고 런타임에 복제하지 않는다.

코드: `MainMenuManager.cs`, `PF_Screen_MainMenuPanel.prefab`, `MainMenu.unity`.

### 닫기 버튼·새 식당 패널 여백 (완료)

새로 만들기·불러오기 닫기는 둘 다 40×40, 글자 24, 패널 오른쪽 위 (−10, −10). 새 식당 패널(`AccordionContainer`) 위·아래 여백은 60. 닫기와 「새 식당 만들기」 줄이 겹치지 않는다.

코드: `MainMenu.unity`, `PF_Screen_NewGamePanel.prefab`.

### 요일 방식 패널 (완료)

기본 손님수 창의 평일·주말과 월~일은 시간대와 같은 위·아래 패널이다. 탭 버튼은 없다. 고른 패널만 `Field`·그림자. 그 패널의 선택만 손님 수·요약에 쓴다. 다른 패널 저장값은 남긴다.

| 영역 | 내용 |
|------|------|
| **위 패널** | 평일·주말. 기본값. |
| **아래 패널** | 요일(월–일). 지원 지역(대전)만. 그 외는 누르면 잠깐 빨강. |
| **모드** | `WizardDayInputMode`. `WeekPart` 또는 `Weekday`. |
| **계산** | `ApplyDayInputMode`가 켜지지 않은 쪽 플래그를 `FromFlags` 전에 뺀다. |
| **지역 변경** | 시/도가 대전을 벗어나면 `WeekPart`로 저장. 열린 손님수 창이 있으면 패널도 바로 평일·주말로 다시 그린다. |

코드: `BlockEditorWizardPanel.cs`, `WizardSimulationCompiler.cs`, `BlockEditorProjectStorage.cs`, `BlockEditorPopulationConnector.cs`.

### 메뉴 개수·탭 (완료)

메뉴 줄 상한 5는 없다. 추가·복구·저장·불러오기가 개수로 막지 않는다. 「최대 5개까지」 글자는 끈다. 사용법에서 「(최대 5개)」도 뺐다. 재료 행 최대 10은 그대로.

메뉴판 탭은 **메뉴 / 기록 / 업종**. 업종은 빈 페이지만. 재료 창 탭은 **재료 / 원가율 / 모델**. 모델은 빈 페이지만.

코드: `BlockEditorRestaurantProfile.cs`, `BlockEditorHelpContentSetup.cs`, `BlockEditorWizard.unity`, `MainMenu.unity`.

---

## 진행 상황 (2026-10-17)

메인 메뉴를 세로로 세운 뒤 설정 버튼을 넣었다. 이후 모서리·크기·그림자는 「진행 상황 (2026-10-18)」이 최신이다.

---

## 진행 상황 (2026-10-16)

기본 손님수 팝업에 지원 지역 요일을 넣었다. 선택만 저장하고 손님 수 배율은 바꾸지 않는다. 시간대는 아침·점심 패널과 운영시간 슬라이더 중 하나만 고른다. 원가율 파란 알림에는 이유 문구를 붙였다. 메뉴판은 마지막 메뉴까지 지울 수 있고, 지운 메뉴는 기록 탭에 남긴다. 기록 탭의 비우기는 그 목록만 지운다. 저장본이 없는 새 식당은 갈비김치찌개와 공기밥으로 시작한다. 메인 메뉴 사용법은 그 흐름에 맞게 9쪽이다.

### 지원 지역 요일 (완료 · 2026-10-18에 패널화)

평일·주말과 월~일은 서로 다른 패널에 있다. 방식은 「진행 상황 (2026-10-18)」 요일 방식 패널이 최신이다. 플래그·배율 없음·지원 지역 목록은 그대로다.

| 영역 | 내용 |
|------|------|
| **플래그** | `DaejeonDayMon`–`DaejeonDaySun`. `WizardGuestCorrectionFlags`에 평일/주말과 같이 저장. `DayOfWeekFlags`에는 없어서 배율에 안 들어감. |
| **지원 지역** | `FloatingWeekdayRegions`. 지금은 `대전광역시`만. |
| **선택** | 패널마다 하나만. 손님 수 요약에는 고른 방식의 선택만. |

유동인구 API(`/sales`)는 아직 호출하지 않음.

### 시간대 패널·운영시간 (완료)

시간대 팝업은 둥근 패널 둘 중 하나만 고른다. 모서리 반지름 10. 안 고른 패널은 `Surface`. 고른 패널은 `Field`이고 그림자는 그보다 진하다(`SoftShadow` 알파 0.32). 안 고른 패널에 마우스를 올리면 이전 단계 버튼·지역 드롭다운과 같이 바탕에 `(0.94, 0.96, 1)`을 곱해 0.08초 동안 바뀐다.

| 영역 | 내용 |
|------|------|
| **위 패널** | 종일, 그리고 아침·점심·저녁·심야 한 줄. 종일은 단독. 개별은 최대 3개·최소 1개. 이 패널을 고르면 기존 시간 배율이 손님 수에 들어간다. |
| **아래 패널** | 운영시간 슬라이더. 00:00–24:00, 15분(96칸), 핸들 둘. 시작이 끝보다 뒤면 자정을 넘긴 구간. 모양은 원가율 슬라이더와 같은 얇은 바와 세로 캡슐 핸들. |
| **모드** | `WizardTimeInputMode`. `Slots` 또는 `Range`. 지원 지역 기본값은 `Range`. |
| **Range** | 종일·아침·점심·저녁·심야 플래그는 `FromFlags` 전에 빼서 시간 배율은 1. 구간은 `WizardDaejeonOpenQuarter` / `CloseQuarter`(0–95)에 저장만 하고 손님 수 식에는 넣지 않음. 칸 문구는 `11:00–17:15`처럼 구간만. 저장 전이면 `11:00–21:00`. |
| **그 외 지역** | 슬라이더 패널은 고를 수 없음. 누르면 잠깐 빨간색 후 `Slots` 유지. 칸 문구는 종일·아침 등만. |

지원 지역 목록은 요일과 같은 `FloatingWeekdayRegions`다. 지역을 추가하면 요일 선택과 운영시간 슬라이더가 함께 켜진다.

코드: `BlockEditorWizardPanel.cs`, `WizardSimulationCompiler.cs`, `BlockEditorProjectStorage.cs`.

### 원가율 알림 문구·슬라이더 (완료)

파란 i는 줄 원가가 가장 큰 재료의 그룹 이유를 해요체로 보여 준다. 섞은 추천%가 그 그룹과 다르면 「다른 재료까지 반영하면 N%를 추천해요.」를 붙인다. 슬라이더는 그대로다.

| 그룹 | 문구 |
|------|------|
| 42% | 소고기 구이는 보통 원가율이 42% 정도예요. |
| 40% | 단가 높은 해산물은 보통 원가율이 40% 정도예요. |
| 36% | 국거리 소고기는 보통 원가율이 36% 정도예요. |
| 35% | 돼지고기나 생선 메뉴는 보통 원가율이 35% 정도예요. |
| 34% | 수입 삼겹살은 국내보다 단가가 낮아, 원가율을 34% 정도로 봐요. |
| 32% | 닭이나 오리 메뉴는 보통 원가율이 32% 정도예요. |
| 28% | 밥이나 과일, 계란·우유는 보통 원가율이 28% 정도예요. |
| 30% | 채소나 양념이 중심이면 보통 원가율이 30% 정도예요. |

원가율 슬라이더 채움은 트랙 왼쪽부터 시작한다. Fill Area 좌우 여백 8px를 없앰. 위아래 8px는 유지. 범위 10–60%는 업종 통계 상한이 아니라, 추천 28–42%가 안에 들어오게 잡아 둔 값이다.

코드: `PopulationGuestCalculator.cs`, `BlockEditorWizardPanel.cs`, `IngredientDatabase.cs`, `BlockEditorRestaurantProfile.cs`.

### 기본 메뉴·재료 창 (완료)

`RestaurantMenuCatalog`가 비어 있는 새 식당만 아래 두 줄로 시작한다. 저장본이 있으면 그 목록을 그대로 연다. 원가율은 둘 다 30%.

| 메뉴 | 가격 | 재료 |
|------|------|------|
| 갈비김치찌개 | 10,000원 | 돼지 갈비 `LIVESTOCK/28` 200g, 배추 `KAMIS/211` 130g, 양파 `KAMIS/245` 30g, 파 `KAMIS/246` 20g |
| 공기밥 | 1,000원 | 없음 |

씬 `BlockEditorWizard`의 메뉴 두 줄도 같은 이름·가격이다. 둘째 줄 재료 칸에 남아 있던 10000g은 비웠다.

### 메뉴판·재료 창 배치 (완료)

기본 손님수·시간대 팝업의 줄 배치와 색은 위 절. 메뉴판과 재료 창에서 바꾼 화면은 아래다.

| 대상 | 배치 |
|------|------|
| **메뉴 / 기록 / 업종 탭** | 메뉴 패널 맨 위. 세 칸 같은 너비. 위쪽 8px, 높이 32, 좌우 14px. 고른 탭은 파랑, 글자는 흰색. 업종은 빈 페이지만. |
| **재료 / 원가율 / 모델 탭** | 재료 패널 맨 위. 세 칸. 모델은 빈 페이지만. |
| **삭제 버튼** | 탭 바로 아래, 위쪽 가운데 44px. 크기 100×30. 메뉴 탭에서만 보인다. |
| **비우기 버튼** | 삭제 버튼과 같은 자리·크기. 기록 탭에서만 보인다. 복구 버튼과 같은 둥근 버튼(`WizardSkin.Field`, 반지름 8), 글자는 「비우기」. |
| **메뉴 목록** | 위 여백 78로 고정해서 탭·삭제 버튼과 겹치지 않음. 아래 여백은 그대로라 추가 버튼 자리는 유지. 여러 번 잡아도 더 줄지 않게 위 여백을 78로 둔다. |
| **기록 목록** | `Scroll_Panel` 사각형을 복사하지 않음. 그 스크롤은 패널보다 가로로 넓고 오른쪽로 밀려 있다(`sizeDelta.x` 49, `anchoredPosition.x` 25.5). 메뉴 줄은 스크롤의 `RectMask2D` 때문에 잘려 보이지만, 기록 페이지는 스크롤 밖이라 복구 버튼이 패널 밖으로 나갔다. 지금은 패널 좌우 16px, 세로는 메뉴 목록과 같은 구간. |
| **재료 패널** | `340×680`, 위치 `x 639`, `y 540`(가로 300, `x 619`에서 늘림). 재료 행 가로 316. 드롭다운 `preferredWidth` 200. 「브로콜리 (친환경)」이 줄바꿈되지 않는 너비. |

### 메뉴 기록 탭 (완료)

메뉴판 맨 위에 탭 **메뉴** / **기록** / **업종**이 있고, 삭제 버튼은 그 아래다. 자리와 크기는 위 「메뉴판·재료 창 배치」. 업종은 빈 페이지. 개수 상한은 「진행 상황 (2026-10-18)」.

| 영역 | 내용 |
|------|------|
| **삭제** | 마지막 메뉴의 이름·가격·원가율·재료를 기록으로 옮긴 뒤 줄을 지운다. 0개까지 가능. |
| **기록** | 이름과 가격, **복구**. 개수 제한 없음. 비어 있으면 「지운 메뉴가 없어요.」 |
| **비우기** | 기록만 모두 지운다. 보이는 메뉴는 그대로. 빈 `archived`가 `RestaurantMenuCatalog`에 저장된다. |
| **저장** | `RestaurantMenuCatalog`의 `archived`. 식당 저장에 같이 남음. 예전 저장본에 필드가 없으면 빈 기록. |
| **추가** | 보이는 줄을 다 지워도 줄을 만들 수 있게, 시작 때 메뉴 줄과 재료 패널 원본을 숨겨 둔다. |

### 사용법 (완료)

메인 메뉴 사용법은 9쪽. `Tools/Block Editor/사용법 설명서 만들기 (MainMenu)`가 `MainMenu`의 `HelpPages`를 다시 만든다. 사진은 `Assets/CaptoneUI/Help/help_1.png`–`help_9.png`. 쪽마다 한 장.

순서: 시작하기, 식당 위치, 메뉴·재료, 알림, 기본 손님수, 시간대, 시뮬레이션, 저장·이어서 진행, 불러오기·식당 관리.

알림 쪽은 재료 창의 메뉴 가격·원가율 안내. 기본 손님수 쪽은 평일·주말과 요일 중 하나만 고른다고 적는다. 시간대 쪽은 시뮬레이션에서 실제로 체험하는 시간이니 신중히 고르라고 안내하고, 대전의 15분 운영시간과 아침–심야는 같이 쓰지 않는다고 적는다.

코드: `BlockEditorRestaurantProfile.cs`, `BlockEditorHelpContentSetup.cs`.

---

## 진행 상황 (2026-10-15)

위저드·재료 패널을 설문지 스킨에 맞추고, 메뉴마다 원가율을 조절할 수 있게 했다. 추천 원가율은 재료 맵과 줄 원가 비중으로 계산해 알림만 띄운다. 슬라이더는 유저 값을 유지한다.

### 메인 메뉴·위저드 스킨 (완료)

| 영역 | 내용 |
|------|------|
| **새 식당 아코디언** | `AccordionController.OnEnable`에서 「새 식당 만들기」「프리셋」을 매번 접음. 클릭하면 다시 펼쳐짐. 라벨 `Preset` → `프리셋` (`NewGameCreator`, `PF_Screen_NewGamePanel`). |
| **색** | `WizardSkin`: 화면 `#EEEFF2`, 카드 `#F4F5F7`, 입력·닫힌 드롭다운·이전/돌아가기 `#E4E6EA`. 파란 주요 버튼과 그 위 흰 글자는 유지. 왼쪽 패널 색은 `Tools/Block Editor/설문지 스킨 적용`으로 씬에 굽는다. |
| **재료 버튼** | `Ingred_Button` 스프라이트만 `Assets/CaptoneUI/Buttons/ingred_button_survey.png`. 크기·위치·클릭은 그대로. |
| **인구 로딩** | 상태가 「불러오는 중」일 때 안내 칸·기본 손님수 칸에 파란 호 스피너 (`PopulationSpinner`, `GuestSpinner`). |
| **시간 입력** | 조리(분)·식사(초) 칸만 반지름 6 둥근 모서리 + 테두리. 손님수 직접입력 칸은 그대로. |

### 재료 패널 탭·원가율 (완료)

예전 고정 문구 「원가율 30%」는 제거. 패널을 열면 **재료** 탭이 먼저 보이고, **원가율** 탭에서 그 메뉴만 조절한다.

| 영역 | 내용 |
|------|------|
| **탭** | 런타임 생성. 재료 탭은 기존 스크롤·`+ 재료`·`− 삭제`. 원가율 탭은 슬라이더 10–60%, 1% 단위, 기본 30%. |
| **저장** | `RestaurantMenuCatalog` 메뉴별 `foodCostRatio`. 예전 저장본에 필드가 없거나 0이면 30%. |
| **가격 하한** | `CostFloor = MenuCost / 그 메뉴 슬라이더 원가율`. `P < CostFloor`일 때만 `up.png`. |
| **알림** | 제목 「알림」. 줄 수 제한 없음. 왼쪽 22px 원 안 흰 `i`, 오른쪽에 문구. |
| **빨간 i** | 시세가 잡힌 메뉴만. `재료원가 ÷ 슬라이더% = 올림 원`과 「N원 이상을 추천합니다.」 |
| **파란 i** | 시세가 잡힌 재료만. `합(줄원가 × 재료 추천원가율) / 합(줄원가)`를 1%로 반올림. 슬라이더는 바꾸지 않음. 시세가 없으면 이 알림 없음. 이유 문구는 위 「진행 상황 (2026-10-16)」. |

### 재료별 추천 원가율 맵 (완료)

`IngredientDatabase.RecommendedFoodCostRatio(source, itemCd)`. 키는 `source/itemCd`. 없는 재료는 `0.30`. 30% 그룹(채소·버섯·양념·콩류)은 맵에 없음.

| 비율 | 재료 |
|------|------|
| 28% | 곡물·서류(쌀·찹쌀·혼합곡·기장·보리쌀·보리·귀리·수수·율무·메밀·고구마·감자), 과일, 계란, 흰우유 |
| 32% | 호두, 아몬드, 육계(닭), 토종닭, 오리 |
| 34% | 삼겹살 (수입) `LIVESTOCK_IMPORT/27` |
| 35% | 일반 생선·마른오징어, 돼지 앞다리·삼겹살(국내)·갈비·목심 |
| 36% | 소 설도, 소 양지 |
| 40% | 전복, 새우, 꽃게, 홍합, 바지락 |
| 42% | 소 안심·등심·갈비, 수입 갈비·갈비살 |

이 숫자는 시세 API 값이 아니다. 그 재료가 메뉴의 주재료일 때 쓸 목표를 코드에 넣어 둔 것이다. 여러 재료는 그램이 아니라 줄 원가 비중으로 섞는다.

코드: `WizardSkin.cs`, `BlockEditorSkinSetup.cs`, `BlockEditorWizardPanel.cs`, `AccordionController.cs`, `NewGameCreator.cs`, `IngredientDatabase.cs`, `MenuPriceRecommender.cs`, `BlockEditorRestaurantProfile.cs`.

---

## 진행 상황 (2026-10-02)

문서·코드 대조로 구버전 서술 정리. 워크스페이스 tip은 `/main`.

### 핵심고객층 산정 (완료)

09-19에 합의한 규칙을 코드에 반영함. 예전 「20~50대 합 / 미구현」 서술은 폐기.

| 영역 | 내용 |
|------|------|
| **기본** | 선택 동 `ageGender`의 **20~60대** 남+여 합 (`SumCoreAgePopulation`) |
| **추가** | 0·10·70·80·90·100세+ 중 `(동비율 − 전국비율) ≥ 3%p`만 포함 (`ResolveCoreAgeSelection`, `CoreAgeInclusionThresholdPercentPoints = 3`) |
| **전국** | `GET /population/national` (`GetNationalPopulation`, 세션 캐시). 드롭다운에 없음. 실패 시 추가 없이 20~60대만 |
| **저장** | Prefs `RestaurantCorePopulation`, `RestaurantCoreExtraAges`. UI 표시 `FormatCoreAgeDisplay()` |
| **코드** | `PopulationGuestCalculator.cs`, `BlockEditorPopulationConnector.FinishCorePopulation`, `BlockEditorWizardPanel` 안내 문구 |

### dongCodeMap 광주·전남 반영 (완료)

`Assets/Resources/Population/dongCodeMap.json` **3627** 읍면동, **17** 시도. 광주광역시 **96**, 전라남도 **324** 포함. 예전 3149·광주/전남 없음 서술은 폐기. national은 이 목록 합산이라 통계청 전국과 다를 수 있음.

### ResultScene 보고서 시각화 (현황)

`ResultSceneReportController`: 그래프 위+설명 아래 **4페이지**(주문 처리 / 매출 / 메뉴별 / 돌발상황). 오른손 A로 다음 페이지, 마지막에서 종료. 셸만 있던 단계에서 확장됨.

### 문서 정리

- 09-19 「핵심고객층 미구현」「dong 3149/광주·전남 없음」·08-30 동일 이슈·저장 「검증 대기」를 현행에 맞춤.
- **미구현 유지:** DemandCeiling·↓, 참가격/KOSIS·읍면동 소득, `startSimu.wav` CaptoneSfx 미연결, Windows exe 재료창 위치/클릭, 볼륨 UI.

---

## 진행 상황 (2026-09-20)

워크스페이스 tip은 `/main`. UI_test 작업은 **cs:116**에서 `/main`에 합쳐졌다.

### UI_test → /main 반영 (완료, **cs:116**)

`/main/debug_sumin/UI_test`(**cs:115**, 이미 main cs:108 머지 포함)를 `/main`에 합침. Ingred / CostFloor / Audio / Wizard + 시뮬(cs:114에서 들어온 TableOrders·UI)이 `/main`에 있다. `_Recovery`·플랜 md·빌드 잔여·로컬 위저드 스케일러 시도는 넣지 않음.

### 메인메뉴 카메라 (완료, **cs:117**)

`HybridVRUIBootstrap`: 메인메뉴에서 `XR Origin`을 끄고, World Space 캔버스의 `worldCamera` / 이름 `Main Camera`만 사용(XR 자식 제외). `stereoTargetEye = None`, URP `allowXRRendering = false`. 씬 좌표는 안 바꿈. Incoming Changes로 cs:116만 받으면 어긋나 보였던 이유 — 이 수정이 그때 체크인되지 않았음.

### Ingred 패널 ↔ 메뉴 버튼 매핑 (완료, **cs:118**)

`OpenIngredPanel`이 연 패널을 `SetAsLastSibling`해서 `GetIngredPanels()` sibling 순서가 매번 바뀌었음. 같은 버튼을 반복해도 다른 패널이 열리고, 아무 버튼이나 1→2→3 순으로만 열림. 지금은 `Ingred_Panel_0`, `_1`, … 이름 고정, 조회는 이름 숫자 순. 클론/삭제 시 다시 붙임. 패널 `SetAsLastSibling` 제거(`Ingred_box`를 앞으로 올리는 건 유지).

### main 시뮬 → UI_test 머지 (완료, **cs:114**)

브랜치: `/main/debug_sumin/UI_test`. UI_test CostFloor/Ingred/Audio/Wizard를 **cs:113**에 먼저 체크인한 뒤 `/main`(**cs:108**)을 합침. 이후 `/main` 반영은 위 **cs:116**.

| 영역 | 내용 |
|------|------|
| **dst 유지** | `BlockEditorWizard.unity`(Ingred/Cost_Rec/메뉴 글자 제한 해제), LiberationSans Fallback |
| **src 수용** | `SimulationRunner.TableOrders.cs`, `SimulationRunner.UI.cs` |
| **충돌 없이 main** | `VRSimulationScene.unity`, ResultScene/`ResultSceneReportController`, `HybridVRUIBootstrap`(메인메뉴 XR 끄기), `EditorBuildSettings`(BlockEditor 빌드 제외), compiler·음식 prefab 등 |

### 원가 하한선 가격 추천 ↑ (완료, DemandCeiling·↓는 보류)

참고: `ingred_guide.md` 단위(원/100g, 계란 원/개). `menu_price_recommendation_spec.md`의 **CostFloor만** 구현. 참가격·KOSIS·읍면동 소득은 쓰지 않음.

| 영역 | 내용 |
|------|------|
| **재료 행 Add/Remove** | 각 `Ingred_Panel`에서 `Ingred_Inputs_Panel` 복제·삭제. 최소 1행·최대 10행. 복제 행에도 재료선택+115개. |
| **그람** | `weight_inputField` `float` (`11`, `11.5`, `,`도 `.`로). 빈 칸·음수·파싱 실패는 그 행을 원가에서 제외. 계란은 같은 칸을 **개수**. |
| **시세** | `IngredientApiClient.Get(..., region: "전국")`. 품목(`source`+`itemCd`)당 1회 캐시. 선택·그람 변경은 0.35초 디바운스. `IngredientPricePicker.TryPickNationwide` — 전국 줄 중 `상품(도매)` 우선. |
| **합산·하한** | 그 메뉴 패널의 **유효 행 전부** `MenuCost`. `CostFloor = MenuCost / 0.30` (`TargetFoodCostRatio`). 카탈로그 115개만 넣으므로 **입력한 재료만**의 하한. |
| **배지** | 메뉴 행 `Cost_Rec_Image`. `P < CostFloor` → `up.png` 표시. 적정·재료 없음·시세 실패 → 숨김. `down.png`는 에셋만 있음(미사용). |
| **원가율 표시** | `RemoveIngred_Button` 왼쪽 런타임 TMP **"원가율 30%"** (입력 아님, 재료선택 캡션보다 작게). |
| **저장** | `RestaurantMenuCatalog` 메뉴별 `ingredients[]` (`displayName`, `source`, `itemCd`, `grams`). 불러오면 행 수·선택·그람 복원. |

코드: `MenuPriceRecommender.cs`, `IngredientPricePicker.cs`, `CostRecIcons` (`Resources/Ingredients/CostRecIcons.asset` → `up.png`/`down.png`). `BlockEditorRestaurantProfile`이 API 클라이언트 부착·행 바인딩.

한계(당시): 빠진 양념·기름만큼 실제 원가보다 낮게 나옴. 기타 재료비 칸 없음. 원가율 유저 편집·재료별 추천은 2026-10-15에 추가(위 절).

### 사운드 (완료)

사용 중인 클립 정본은 `Assets/CaptoneUI/Sounds/`. `AudioManager`는 `Resources/CaptoneSfx.asset`으로만 클립을 읽는다 (`Resources/Sfx/DM-CGS-*` 직접 로드 없음).

| 영역 | 내용 |
|------|------|
| **메뉴·에디터 BGM** | `backgroundMusic.mp3`. `MenuBackgroundMusic` + 씬 오브젝트 `BGM_MenuMusic` (`MainMenu` / `BlockEditor` / `BlockEditorWizard`). DontDestroyOnLoad로 세 씬 전환 시 끊김 없이 루프(볼륨 0.5). `VRSimulationScene`·`ResultScene` 진입 시 Stop 후 제거. |
| **시뮬 식당 BGM** | `VRSimulationScene`의 `BGM_RestaurantSound` → `restaurant_sound.mp3` (기존 유지, 메뉴 BGM과 겹치지 않음). |
| **버튼 클릭음** | `AudioManager`가 전역 `Button`에 `PlayButtonClick` 연결. 클립 `clickSound.wav`. |
| **드롭다운 클릭음** | 같은 클릭음. 캡션 클릭(열기/다시 눌러 닫기) + 항목 선택(`IsExpanded`일 때만). TMP·UGUI 모두. 리스트/`Blocker` 전역 스캔은 하지 않음(Show 버벅임 방지). 코드로 값 넣기·바깥 클릭 닫기는 무음. |
| **효과음 폴더 정리** | `Resources/Sfx`에 있던 사용 클립을 목적 이름으로 `CaptoneUI/Sounds`로 이동(guid 유지). 팩에 없던 DM-CGS 01/12/24/27/28은 `Casual Game Sounds U6/CasualGameSounds/`에 원본 이름으로 복사. 25·발소리는 팩에 이미 있어 복사 안 함. |

**CaptoneUI/Sounds 클립**

| 파일 | 용도 |
|------|------|
| `backgroundMusic.mp3` | 메인메뉴·블록에디터 BGM |
| `restaurant_sound.mp3` | VR 시뮬 식당 앰비언트 |
| `startSimu.wav` | (폴더에 있음, 시뮬 시작음) |
| `clickSound.wav` | 버튼·드롭다운 클릭 |
| `resultScene.wav` | 결과 씬 진입 |
| `complaintTriggered.wav` / `complaintFailed.wav` | 불만 발생/실패 |
| `guestOrder.wav` | 손님 주문 |
| `delayExit.wav` | 일반 지연 퇴장 |
| `footstepFemale.wav` / `footstepMale.wav` | 손님 발소리 |

로드: `CaptoneSfx.cs` + `Assets/Resources/CaptoneSfx.asset` → `AudioManager`가 `Resources.Load<CaptoneSfx>("CaptoneSfx")`. BGM은 씬 `AudioSource`가 wav/mp3를 직접 참조.

### 재료 드롭다운·시세 데이터 구조 (완료)

참고: `ingred_guide.md`(조회 경로·115품목·응답 JSON). 시세 실호출·CostFloor는 위 「원가 하한선 가격 추천」.

| 영역 | 내용 |
|------|------|
| **Ingred 패널 안정화** | `TMP_Dropdown` Start 전에 패널이 꺼져 있으면 Show NRE → 한 프레임 워밍업 후 숨김. `Ingred_Blocker` OnClick 런타임 재연결. 드롭다운 바깥 클릭 닫기는 TMP 기본 Blocker + `HideOpenIngredDropdowns`. Input System만 사용(레거시 `Input`은 `ENABLE_LEGACY_INPUT_MANAGER`일 때만). |
| **조회 가능 재료 목록** | `ingred_inputField`에 **"재료선택"** + 가이드 조회 가능 **115개**(KAMIS 98 + LIVESTOCK 10 + LIVESTOCK_IMPORT 3 + POULTRY 4). 데이터 없음 17개(딸기·굴 등, 조회 시 500)는 제외. |
| **동명 표시** | `삼겹살 (국내)`/`삼겹살 (수입)`. 브로콜리 `261`→**친환경**, `280`→**일반**. |
| **로컬 카탈로그** | `Assets/Resources/Ingredients/ingredientCatalog.json` → `IngredientDatabase` (`TryLoad` / `GetDisplayNames`). 인구 `dongCodeMap`과 같은 방식. |
| **시세 DTO·클라이언트** | 가이드 §8: `IngredientResponse` / `IngredientPriceRow`. `IngredientApiClient.Get` → `GET {baseUrl}/ingredients/{source}/{itemCd}?region=전국`, 헤더 `x-api-key`. 위저드에서 재료+그람이 유효하면 호출. |

단위: 가이드는 **원/100g**(계란은 원/개). 명세 kg 공식은 쓰지 않음.

### 알려진 문제 / 다음 (재료·가격)

- **DemandCeiling·↓** 보류. 이후 읍면동×연령대×소득. `down.png`는 그때 `Cost_Rec_Image`에 사용.
- 메뉴·시나리오명 한글 IME+Backspace 예외: 11자 제한은 악화 요인이었고 근본은 TMP가 조합 길이를 저장 문자열에 더해 지우던 것 → **2026-10-19**에 `Packages/com.unity.ugui` 임베드로 수정(**cs:127–129**). 이름 입력 중 가격 추천 생략·블록 메뉴 반영 디바운스는 유지.
- 카탈로그 115개로 요리 재료를 다 못 넣음 → CostFloor는 입력 재료 기준.
- 원가율 고정 30% 표시는 2026-10-15에 메뉴별 슬라이더·재료 추천 알림으로 바뀜.
- Windows exe에서 재료창 위치/클릭이 에디터와 다르게 보이던 건 **미해결**(스케일러·XR 레이캐스터 로컬 시도는 `/main`에 넣지 않음).

### 알려진 문제 / 다음 (사운드)

- 드롭다운에서 **이미 선택된 항목을 다시 고르면** Unity가 `onValueChanged`를 안 보내서 클릭음 없음(목록은 닫힘).
- 드롭다운 **바깥(Blocker) 클릭으로 닫기**는 클릭음 없음 (의도).
- 볼륨 슬라이더·뮤트 UI 없음.
- `startSimu.wav`는 폴더에만 있고 `AudioManager`/`CaptoneSfx` 미연결.

---

## 진행 상황 (2026-09-19)

### UI_test / 위저드 메뉴·재료 패널 (완료)

브랜치: `/main/debug_sumin/UI_test` (머지 후 tip **cs:102** 기준; 이후 씬 작업은 로컬·추가 체크인 가능).

| 영역 | 내용 |
|------|------|
| **main → UI_test 머지** | UI_test 작업 먼저 체크인(cs:100–101) 후 `cm merge /main --keepdestination`. main cs:99(사운드·시뮬 등) 수용. 충돌 3건(`BlockEditorWizard.unity`, `BlockEditorWizardPanel.cs`, LiberationSans Fallback)은 UI_test 유지. |
| **Ingred_Button** | 메뉴 행 `Inputs_Panel`에 `LayoutElement.ignoreLayout`, Scroll 마스크 안 배치. AddMenu 복제 시 버튼 유지. |
| **메뉴↔Ingred_Panel 1:1** | `BlockEditorRestaurantProfile`: `Ingred_box` 아래 패널을 메뉴 행 수와 동기화. 열 때 sibling을 바꾸면 버튼과 엇갈림 → 2026-09-20에 `Ingred_Panel_{index}` 이름으로 고정. `Ingred_Blocker`로 뒤 UI 클릭 차단·바깥 클릭 닫기. |
| **AutoSave 정리** | `BlockEditorProjectStorage.DestroyRunnerIfExists` → `DestroyImmediate`. `BlockEditorEditModeUpdater` ExitingPlayMode/EnteredEditMode에서 잔여 호스트 정리. |
| **Ingred_Panel UI** | `Menu_Panel` 구조를 `Ingred_Panel`(300×680)에 복제·축소. `Ingred_Scroll_*` / `Ingred_Inputs_Panel` / `AddIngred_Button`·`RemoveIngred_Button`(70×26). 행: `ingred_inputField`(TMP_Dropdown) · `weight_inputField` · `g_Text`. 메뉴 `Inputs_Panel` Find 충돌 방지용 이름 분리. |
| **드롭다운 스타일** | `ingred_inputField` 비주얼을 `Location_sido_Dropdown` 복제 기준으로 맞춤. 크기(~162×56)·문구 **"재료선택"** 유지. |

### 알려진 문제 / 다음

- `AudioManager`는 복구됨 (`Assets/Scripts/Audio/AudioManager.cs`). 사운드 정본·로드는 위 「진행 상황 (2026-09-20)」.
- 재료 드롭다운(115개)·Add/Remove 행·그람·시세 GET·CostFloor↑는 구현됨. **미구현:** DemandCeiling·↓, 참가격/KOSIS, 읍면동 소득.
- `BlockEditorWizardPanel`이 머지 시 UI_test 쪽으로 keepdestination 됨 — main 쪽 WizardPanel 단독 변경이 있으면 수동 재합칠 수 있음.

### 인구·핵심고객층 설계 합의 → 구현 (완료)

2026-09-19에 규칙을 정했고, 이후 코드에 반영됨(상세는 위 「진행 상황 (2026-10-02)」·「데이터 사용 · 주요 공식」). N은 **3%p** 고정(나이대별 N은 보류).

- 행정동 단위 조회, 전국은 지역 선택이 아니라 비교 기준 (`GET /population/national`)
- 핵심 기본: **20~60대** 항상
- 추가: 0·10·70·80·90·100세+ 중 `(동비율 − 전국비율) ≥ 3%p`인 밴드만
- 전국 API 실패 시 20~60대만. 과다 1~4위 교체안·시도 목록에 전국 넣기는 쓰지 않음
- `dongCodeMap.json`은 이후 **3627**개로 갱신(광주·전남 포함). national은 보유 동 합산(통계청 전국 아님)

상세는 아래 「인구 API」·「손님·보정치」.

---

## 진행 상황 (2026-08-30)

### 완료된 작업

| 영역 | 내용 |
|------|------|
| **저장·불러오기 전면 개편** | `BlockEditorProjectStorage`: `ClearProjectData`, replace-load `LoadAll`, `TryRunPendingLoad`, `HasSavedSnapshot`, `SaveSnapshotFromPrefsOnly`, 저장 검증 로그 |
| **오케스트레이션** | `BlockEditorSceneBootstrap` 단일 PendingLoad, Profile 이중 LoadAll 제거, `NewGameCreator`→`ClearProjectData`, `MainMenuManager` 스냅샷 없으면 불러오기 차단 |
| **저장 경로 보강** | 돌아가기/적용 전 `EnsureUiBound`, Play Stop 시 Prefs→스냅샷만, inactive 위자드 패널 flush |
| **메뉴 UI** | `AddMenu_Button` 중복 리스너 방지, 저장된 메뉴 행 수만큼 `Inputs_Panel` 자동 생성 |
| **Location/인구 (1차)** | placeholder(`Option A/B/C`) 스냅샷·저장 제외, Prefs 우선 복원, `RunNormalStartupIfNeeded`, `SanitizeLocationPrefs` |
| **씬 부트스트랩** | Canvas scale 복구, Wizard 패널 enable, PendingLoad gate |
| **`fix_population_load` 적용 (2026-08-30)** | `RefreshFromSavedLocationUntilReady` 폴링 코루틴(최대 2초, `EnsureInitialized` 매 프레임 재시도)으로 1회성 재시도 대체; `populationFetchInProgress` 플래그로 인구 API 진행 중 스냅샷 쓰기 시 이전 값 보존(`CollectSnapshotEntries`+`LoadExistingSnapshotEntries`); `PopulationConnector.Start()`에 PendingLoad 3초 미소비 시 일반 초기화 fallback 추가. `FlushLocationToPrefs`의 placeholder 유지는 기존 `SaveLocationPref` 스킵 로직으로 이미 해결되어 있음을 확인, 코드 변경 없음. |
| **씬 재진입 시 Bootstrap/Connector 미생성 버그 수정 (2026-08-30, 근본 원인)** | `BlockEditorSceneBootstrap`·`BlockEditorPopulationConnector`·`BlockEditorRestaurantProfile`(BlockEditor 씬용)가 모두 `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`로 자기 자신을 1회만 생성했음 — 이 어트리뷰트는 **Play 세션당 정확히 1번**만 실행되어, 돌아가기→불러오기로 같은 씬을 재진입해도 재실행되지 않음. 그 결과 `BlockEditorSceneBootstrap`이 재생성 안 됨→`TryRunPendingLoad()` 영원히 미호출→`PendingLoadKey` 소비 안 됨→`BlockEditorPopulationConnector`도 미생성→드롭다운은 씬 파일의 원본 placeholder(Option A/B/C)로 방치, `BlockEditorRestaurantProfile.StartLoadSequence()`는 "PendingLoad 대기 중"으로 판단해 자체 로드도 스킵 → 이름/메뉴까지 전부 비어보임(단, `PlayerPrefs` 자체의 저장 데이터는 훼손되지 않고 그대로 남아있었음 — 순수 UI 미반영 버그). 3개 파일 모두 `SceneManager.sceneLoaded` 구독 방식으로 변경해 씬 재진입마다 재설치되도록 수정. `BlockEditorRestaurantProfile.LoadProfileIntoUI()`에도 저장 경로와 대칭으로 `EnsureUiBound()` 방어 호출 추가. **Unity 에디터(Play 모드) 재현·검증 완료**: 돌아가기→불러오기 재현 시나리오에서 드롭다운·식당 이름 모두 정상 복원 확인. |
| **시도→시군구→읍면동 캐스케이드 버그 수정 (2026-08-30)** | `RefreshSigungu`/`RefreshDong`이 방금 바뀐 드롭다운 값보다 **저장 전(Save 호출 전)의 예전 Prefs 값을 우선** 읽고 있었음 — 시군구를 새로 고르면 `OnSigunguChanged`가 `SaveLocation()`을 부르기 *전에* `RefreshDong`부터 실행해, 아직 저장되지 않은 예전 시군구 Prefs로 읍면동 목록을 조회 → sido/sigungu 불일치로 읍면동 목록이 비거나 엉뚱하게 나옴. `Current(dropdown)`을 우선하고 비어있을 때만 Prefs로 폴백하도록 우선순위를 뒤집어 수정. **Play 모드에서 TMP_Dropdown.value를 직접 조작해 재현·검증**: 강릉시→춘천시로 변경 시 읍면동이 실제 춘천시 동(강남동 등)으로 정상 갱신됨 확인. |

### 알려진 문제 (미해결)

- (에디터 표시 전용, 기능엔 영향 없음) `BlockEditorWizardPanel`은 `[ExecuteAlways]`지만 씬에 기본 비활성 상태로 저장돼 있고, `BlockEditorSceneBootstrap.PrepareScene()`의 `wizardPanel.enabled = true`는 `Application.isPlaying`일 때만 실행됨 → Play를 누르지 않은 순수 에디터 뷰에서는 위저드 패널이 꺼져 있어 그 아래의 구형 `NodeWorkspaceManager` UI(손님 입장/자동 착석/…/RUN VR 탭바)가 그대로 보임. Play를 누르면 `EnforceWizardOnly()`가 정리해 사라짐. 에디터 뷰에서도 자동 정리할지는 사용자 확인 대기 중.
- (참고, 버그 아님) 완전히 비어 있는 스냅샷(한 번도 인구 API가 완료되지 않은 채 저장된 경우)은 여전히 Location/인구 복원 불가 — 저장할 데이터 자체가 없었으므로 정상.

### 이전에 완료된 UI/위저드 항목 (요약)

- 7/7 불만 메시지 NRE 수정, 인구 없을 때 `PopulationNoticeOverlay` 알림
- 인구 API 실패 문구: `"인구를 불러올 수 없습니다."`
- ResultScene 초기 `Result_Panel` 셸 → 이후 4페이지 시각화로 확장(위 「진행 상황 (2026-10-02)」)
- 위저드 오버레이 폰트 +30% 등

---

## 루트 파일

| 파일 | 역할 |
|------|------|
| `AGENTS.md` | AI 에이전트용 Unity 작업 가이드 |
| `ignore.conf` | Unity Version Control(Plastic) 무시 목록 |
| `Block-Block.slnx` | IDE 솔루션(여러 `.csproj` 묶음) |
| `PROJECT_INFO.md` | 본 프로젝트 작업·구조 메모 |
| `intent/` | 구현 전 의도(proto-spec). Claude Academy intent.md. 템플릿 `_TEMPLATE.md` |
| `ingred_guide.md` | 원자재 시세 API 가이드(115품목·응답·지역) |
| `menu_price_recommendation_spec.md` | 메뉴 가격 추천 공식. CostFloor(↑) 구현됨. DemandCeiling(↓) 미구현 |

루트에 두었던 `fix*.py`, `recovered*`, SRP CommandBuffer 생성 `.cs`는 삭제함(일회성 패치·복구·패키지 생성 잔여물).

---

## 데이터 사용 · 주요 공식

코드 기준. 상세 명세는 `ingred_guide.md`, `menu_price_recommendation_spec.md`.

### 데이터 소스

| 데이터 | 어디서 | 어디에 쓰나 |
|--------|--------|-------------|
| 행정동 목록 | `Resources/Population/dongCodeMap.json` (**3619** 읍면동, 시도 16개, 전남광주통합특별시 419 포함) | 시도→시군구→읍면동 드롭다운. 지역 코드만 고름 |
| 선택 동 인구 | `GET /population/{10자리코드}` | `totalPopulation`, `ageGender`, `restaurantCount` |
| 전국 인구 | `GET /population/national` (세션 캐시) | 핵심고객층 **비교 기준**. 드롭다운에 없음 |
| 재료 카탈로그 | `Resources/Ingredients/ingredientCatalog.json` (115개) | `ingred_inputField` 목록. 시세 없는 17개 제외 |
| 재료 시세 | `GET /ingredients/{source}/{itemCd}?region=전국` | 행별 원가. 품목당 1회 캐시 |
| 위저드 설정 | PlayerPrefs | 손님 모드·보정 플래그·조리/식사 시간 → `CommandData` |

주소·키: `Resources/ApiConfig.txt` (로컬 `UserSettings/PopulationApiConfig.local.json`). 키가 있을 때만 헤더 `x-api-key`를 보낸다. 없으면 일반 사용자로 조회.

---

### 1. 핵심고객층

선택 동의 `ageGender`(0·10·…·90·100세+, 남+여)와 전국 `ageGender`를 비교한다.

```
밴드인원(B) = maleBs + femaleBs

기본 = Σ 밴드인원(20, 30, 40, 50, 60)     // 전국 대비 낮아도 포함

동비율(B)   = 100 × 밴드인원_동(B) / Σ 11밴드_동
전국비율(B) = 100 × 밴드인원_전국(B) / Σ 11밴드_전국

추가 후보 B ∈ {0, 10, 70, 80, 90, 100}:
  동비율(B) − 전국비율(B) ≥ 3  이면 그 밴드 인원을 더함

핵심인구 = 기본 + 추가합
```

전국 API 실패 시 추가 없이 20~60대만. Prefs `RestaurantCorePopulation`, `RestaurantCoreExtraAges`.

---

### 2. 손님 수

`populationBasis`는 모드에 따라 전체 인구(`totalPopulation`) 또는 핵심인구. 매출기반 탭은 아직 기본 모드와 같은 계산이다. 직접입력이면 유저가 넣은 수(5–100)를 기본으로 쓰고 보정만 곱하며, 결과도 5–100으로 제한한다.

```
기본손님 = round(populationBasis / restaurantCount)

보정배율 = (시간대) × (요일, 있으면) × (날씨, 있으면)

최종손님 = clamp(round(기본손님 × 보정배율), 5, 1000)
```

인구 또는 가맹점 수가 0이면 기본은 0, 최종은 최소값 5.

**시간대** (종일과 개별은 동시 불가. 개별은 최대 3개)

| 선택 | 배율 |
|------|------|
| 종일 | 1.00 |
| 아침·점심·저녁·심야 | 각 가중치/4 를 **합산**해 하나의 배율. 아침 0.70, 점심 1.20, 저녁 1.30, 심야 0.50 |

예: 점심+저녁 → `(1.20 + 1.30) / 4 = 0.625`

`WizardTimeInputMode`가 `Range`이면 위 시간 배율은 곱하지 않는다(×1). 운영시간 구간은 저장만 한다. 위 「진행 상황 (2026-10-16)」.

**요일** 평일 1.00 / 주말 1.20 (하나만, 해제하면 곱하지 않음)

**지원 지역 요일** 월–일 중 하나만 저장(`DaejeonDayMon`–`DaejeonDaySun`). 평일·주말과 배타 패널(`WizardDayInputMode`). 지금은 대전광역시만. 배율에 넣지 않음. 위 「진행 상황 (2026-10-18)」.

**날씨** 맑음 1.00 / 비 0.85 / 폭우 0.70 / 폭설 0.70 (상호배타, 한 줄). 폭염 0.70은 세로선 오른쪽. 맑음·비·폭우와 병행 가능, 폭설과는 불가.

시뮬: `WizardSimulationCompiler` → `CommandData.totalGuestCount` → `GuestArrival`이 그만큼 스폰.

---

### 3. 재료 시세 → 원가 하한선 (CostFloor) — 구현됨

카탈로그에서 `source`+`itemCd`를 고르고, 시세는 **전국** 줄만 쓴다. 우선순위: `상품`+`도매` ⊂ `도매` ⊂ 그 지역 첫 줄.

단위는 가이드 **원/100g**. 명세의 kg 공식은 쓰지 않음. 계란(`POULTRY`/`egg` 또는 unit에 `개`)은 입력값을 **개수**.

```
재료비_i = 원/개인 경우  price_i × 개수_i
         그 외         price_i × (grams_i / 100)

MenuCost  = Σ 재료비_i          // 그람·시세가 유효한 행만
R         = 그 메뉴 슬라이더     // 10–60%, 기본 0.30. 저장 foodCostRatio. 0이면 0.30
CostFloor = MenuCost / R
추천R     = Σ(재료비_i × 재료추천R_i) / MenuCost   // 1% 반올림. 파란 알림만. 슬라이더 불변

P < CostFloor  →  Cost_Rec_Image = up.png, 빨간 i에 식과 「올림(CostFloor)원 이상」
그 외          →  배지 숨김. 시세가 있으면 빨간 i의 계산 안내는 유지
```

예: 시세 2,931원/100g, 300g, 슬라이더 30% → 재료비 8,793원 → 하한 **29,310원**. 슬라이더를 42%로 올리면 하한은 8,793 / 0.42.

재료 추천 원가율은 `IngredientDatabase.RecommendedFoodCostRatio`. 그룹은 위 「진행 상황 (2026-10-15)」. 115개만 넣을 수 있어 CostFloor는 **입력한 재료만**의 하한.

---

### 4. 소비력 상한선 (DemandCeiling) — 미구현

명세만 있음. 참가격·KOSIS·읍면동 소득 미연동. `down.png` 미사용.

```
EconActiveRatio      = 인구(20~59) / 인구(전체)
PurchasingPowerIndex = 1 + α × (EconActiveRatio − BaselineRatio)   // α 기본 0.5
DemandCeiling        = 참가격기준가 × (KOSIS세부품목 / KOSIS매핑품목) × PurchasingPowerIndex
P > DemandCeiling    → ↓
```

---

### 5. 조리·식사 시간

| 값 | 공식 |
|----|------|
| 메뉴 조리 | UI는 **분**(1~1440, 기본 10). 시간압축 ON이면 시뮬 초 = 분, OFF면 분×60. `CookFood` 블록 자체 min/max는 5~10초 고정 |
| 메뉴 식사 | UI는 **초**(1~120, 기본 5). 압축 ON이면 그대로, OFF면 ×60 → `menuEatTimes` → `FoodOrderUnit.eatDuration` |
| 테이블 식사 대기 | `max(eatDuration)`. 전부 0이면 `tableEatingDuration` |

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

## 인구 API

로컬 DB가 아니라 REST. 클라: `PopulationApiClient` → `GET {baseUrl}/population/{regionCode}`, 키가 있을 때만 헤더 `x-api-key`. 주소·키는 `Assets/Resources/ApiConfig.txt` (로컬 덮어쓰기 `UserSettings/PopulationApiConfig.local.json`).

| 경로 | 용도 |
|------|------|
| `/population/{10자리 행정동코드}` | 선택 동의 인구·나이×성별·가맹점 수 (**현행**) |
| `/population/national` | 보유 동 합산 전국. 드롭다운에 없음. 핵심고객층 비교 기준 (`GetNationalPopulation`, 세션 캐시) |

응답(`PopulationData`): `regionCode`, `regionName`, `totalPopulation`, `malePopulation`, `femalePopulation`, `ageGender`(0대~90대·100세+ 남/여), `restaurantCount`, `restaurantCountEstimated`, `updatedAt`.

지역 목록: `Assets/Resources/Population/dongCodeMap.json` **3619** 읍면동. 시도→시군구→읍면동. **16개 시도** (`전남광주통합특별시` 419 포함). 세종은 시/군/구 없음. 강원·전북은 `강원특별자치도`·`전북특별자치도`. national은 이 목록의 합이라 통계청 전국과 다를 수 있음.

손님 수 공식은 위 「데이터 사용 · 주요 공식」.

---

## 손님·보정치

- 소스 모드: 기본(전체 인구) / 핵심고객층 / 직접선택 / 매출기반(기능 없음, 팀 단위 표시)
- **현행 핵심:** `ResolveCoreAgeSelection` — 20~60대 기본 + `(동비율 − 전국비율) ≥ 3%p`인 0·10·70·80·90·100세+. 전국 실패 시 20~60대만. 공식은 위 「데이터 사용 · 주요 공식」
- Prefs: `WizardGuestSourceMode`, `WizardGuestCorrectionFlags`, `WizardBaseGuestCount`, `WizardManualGuestCount`, `RestaurantCorePopulation`, `RestaurantCoreExtraAges` 등
- **시간대** (1페이지 팝업):
  - **종일** 단독 선택
  - **아침·점심·저녁·심야** 복수 선택(최대 3개, 최소 1개; 종일과 동시 불가)
  - 종일 ×1; 개별 슬롯은 `(가중치/4)`를 **합산**해 한 배율로 적용
  - **운영시간 (지원 지역: 대전)**: 시간대 버튼 패널과 슬라이더 패널 중 하나만 고른다. 슬라이더를 고르면 종일·아침·점심·저녁·심야 배율은 1이고, 15분 구간은 저장만 한다. 지원 지역이 아니면 슬라이더 패널은 빨간 점멸 후 시간대 패널이 유지된다.
- 요일: 평일 / 주말 (하나만, 해제 가능)
- 지원 지역 요일: 월–일 (하나만, 해제 가능). `FloatingWeekdayRegions`(현재 대전광역시)일 때만 저장·파란 선택. 그 외는 빨간 점멸 후 미선택. 손님 수 배율에는 미반영
- **날씨** (기본 손님수 팝업, 한 줄):
  - 맑음×1.00 / 비×0.85 / 폭우×0.70 / 폭설×0.70, 상호배타
  - 세로선 오른쪽 폭염×0.70. 맑음/비/폭우와 병행 가능·폭설과는 불가
  - 예전에 저장된 `DiningOut` 플래그는 계산하지 않음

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

## 저장·불러오기·적용

통합 저장: `BlockEditorProjectStorage.cs`

| API / 키 | 역할 |
|----------|------|
| `ClearProjectData()` | 새 프로젝트 시 registry 전체 Prefs + 스냅샷 + `BlockSaveData` + `PendingLoadKey` 삭제 |
| `SaveAll()` | `EnsureUiBound` → `FlushLocationToPrefs` → 메뉴판 UI → 위자드 flush(inactive 포함) → 스냅샷 JSON → `PlayerPrefs.Save()` + 검증 로그 |
| `LoadAll()` | **replace-load**: registry Prefs 삭제 → 스냅샷만 복원 → `SanitizeLocationPrefs` → UI/Location/위자드/메뉴 블록 → `RunNormalStartupIfNeeded` → 다음 프레임 Location 재적용 1회 |
| `TryRunPendingLoad()` | PendingLoad 단일 진입점 — gate 소비 후 `LoadAll()` 1회 |
| `HasSavedSnapshot()` | 스냅샷 JSON 존재·entries>0 여부 (불러오기 버튼 활성화) |
| `SaveSnapshotFromPrefsOnly()` | UI flush 없이 Prefs→스냅샷만 (Play Stop) |
| `ScheduleAutoSave()` | 변경 후 0.4초 디바운스 → `SaveAll()` |
| `SaveAllExplicit()` | **적용** 버튼 — `SaveAll()` + 저장 로그 |
| `SaveAllBeforeSceneChange()` | **돌아가기** — UI 바인딩 보장 후 `SaveAll()`, 다음 `OnDisable` 1회 스킵 |
| `BlockEditorProjectLoadPending` | 메인 메뉴 **불러오기** 시 1로 설정 → `BlockEditorWizard` 진입 후 `TryRunPendingLoad()` |

**자동 저장**: 메뉴판·위자드·인구 연동 변경 시 `ScheduleAutoSave`. 씬 이탈(`OnDisable`) 시 `SaveAll()` (돌아가기 직후 1회 스킵). **Play Stop**(`!Application.isPlaying`)은 `SaveSnapshotFromPrefsOnly()`만 — Option A 오염 방지 + Prefs→스냅샷 동기화. 씬 전환 시 디바운스 AutoSave 취소·비에디터 씬에서는 `SaveAll` 미실행.

**씬 부트스트랩** (`BlockEditorSceneBootstrap`): `BlockEditor`/`BlockEditorWizard` 진입 시 `ResetPendingLoadGate`, Canvas scale 복구, Wizard 패널 enable, PendingLoad `TryRunPendingLoad()` **단일** 실행.

**불러오기**: `MainMenuManager.OpenSavedProject` → `HasSavedSnapshot()` 검사 → `PendingLoadKey=1` → 씬 로드 → Bootstrap `TryRunPendingLoad()` → `BlockEditorRestaurantProfile`은 `WasPendingLoadConsumed()`이면 일반 로드 스킵.

**버튼 역할**

| 버튼 | 동작 |
|------|------|
| `Apply_Button` | `SaveAllExplicit()` |
| `Button_SaveGraph` | `SaveAll()` 후 노드 그래프(`BlockSaveData`) 저장 |
| `RunSimulation` / `RunButton` | 실행 전 `SaveAll()` |
| `ReturnToMainMenu_Button` | `SaveAllBeforeSceneChange()` 후 메인 메뉴 (언로드 `OnDisable` 이중 저장 방지) |

**새 프로젝트**: `NewGameCreator`가 `ClearProjectData()` — 이전 메뉴·Location·위자드·인구 Prefs 잔존 방지.

스냅샷 **제외**: `SimulationData`, `SimulationDataSource`, `BlockSaveData`, `ProjectName`.

**메뉴 복원**: 저장된 `RestaurantMenuCatalog`의 `items` 수만큼 `Inputs_Panel` 행을 만든다. 0개도 되고 상한도 없다. `archived`는 기록 탭이다. 비우면 빈 목록으로 저장된다. 키가 없으면 갈비김치찌개·공기밥. 위 「진행 상황 (2026-10-18)」·「(2026-10-16)」.

**위치 복원**: `BlockEditorPopulationConnector` — PendingLoad 시 `Start`에서 Apply/Request만 defer, `LoadAll` 완료 후 `RunNormalStartupIfNeeded`. replace-load로 stale Prefs 제거. placeholder(`Option A/B/C`)는 스냅샷·저장에서 제외. 인구 캐시는 `RegionCode`+`PopulationKey` Prefs로 판정. `SaveAll()`은 `FlushLocationToPrefs()` 선행, Location/인구 누락 시 warning.

**메뉴 추가 버튼**: `AddMenu_Button`/`RemoveMenu_Button` 리스너는 `BindMenuRowButtons()`에서 1회만 등록 (`RemoveListener` 후 `AddListener`).

**저장 필수 경로**: BlockEditor에서 **돌아가기** 또는 **적용** (Play Stop은 Prefs→스냅샷 동기화만).

**현재 한계**: 위 「진행 상황」 참고 — `fix_population_load` 적용·Unity 에디터(Play) 검증 완료. 빈 스냅샷·에디터 뷰 위저드 비활성 표시는 08-30 「알려진 문제」 참고.

---

## 주요 Prefs 키

| 키 | 용도 |
|----|------|
| `WizardSelectedMenus` | 메뉴 선택 (`*`=전체) |
| `WizardMenuCookTimesJson` | 메뉴별 조리(분) |
| `WizardCookTimeCompress` | 시간압축(1분=1초) |
| `WizardMenuEatTimesJson` | 메뉴별 식사(초) |
| `WizardGuestCorrectionFlags` | 시간대·평일/주말·지원 지역 요일(`DaejeonDayMon`–`Sun`)·날씨 |
| `WizardDaejeonOpenQuarter` / `WizardDaejeonCloseQuarter` | 대전 운영시간 15분 칸(0–95). 없으면 미저장 |
| `WizardTimeInputMode` | `Slots`(아침·점심 배율) 또는 `Range`(운영시간 저장, 시간 배율 1). 지원 지역 기본값 `Range` |
| `RestaurantWizard_S{step}_R{row}(_Value)` | 단계별 행 선택 |

---

## 주요 파일

- `Assets/Scripts/UI/BlockEditor/BlockEditorProjectStorage.cs`
- `Assets/Scripts/UI/BlockEditor/BlockEditorSceneBootstrap.cs`
- `Assets/Scripts/UI/BlockEditor/BlockEditorRestaurantProfile.cs`
- `Assets/Scripts/UI/BlockEditor/BlockEditorWizardPanel.cs`
- `Assets/Scripts/UI/BlockEditor/LocationTMPDropdown.cs`
- `Assets/Scripts/UI/BlockEditor/DropdownHoverTooltip.cs`
- `Assets/Scripts/UI/HybridVRUIBootstrap.cs`
- `Assets/Legacy/BlockEditor/BlockEditor.unity`
- `Assets/Scripts/Data/Population/BlockEditorPopulationConnector.cs`
- `Assets/Scripts/Data/Population/PopulationApiClient.cs`
- `Assets/Resources/Population/dongCodeMap.json`
- `Assets/Scripts/UI/MainMenu/MainMenuManager.cs`
- `Assets/Scripts/Data/Compiler/WizardSimulationCompiler.cs`
- `Assets/Scripts/Data/Compiler/CommandData.cs`
- `Assets/Scripts/Data/Population/PopulationGuestCalculator.cs`
- `Assets/Scripts/Simulation/TableOrderData.cs`
- `Assets/Scripts/UI/SimulationRunner/SimulationRunner.CompressedBlocks.cs`
- `Assets/Scripts/UI/SimulationRunner/SimulationRunner.TableOrders.cs`
- `Assets/Scripts/Audio/AudioManager.cs`
- `Assets/Scripts/Audio/MenuBackgroundMusic.cs`
- `Assets/Scripts/Audio/CaptoneSfx.cs`
- `Assets/Resources/CaptoneSfx.asset`
- `Assets/CaptoneUI/Sounds/`
- `Assets/Scripts/Data/Ingredients/IngredientModels.cs`
- `Assets/Scripts/Data/Ingredients/IngredientDatabase.cs`
- `Assets/Scripts/Data/Ingredients/IngredientApiClient.cs`
- `Assets/Scripts/Data/Ingredients/IngredientPricePicker.cs`
- `Assets/Scripts/Data/Ingredients/MenuPriceRecommender.cs`
- `Assets/Scripts/Data/Ingredients/CostRecIcons.cs`
- `Assets/Resources/Ingredients/ingredientCatalog.json`
- `Assets/Resources/Ingredients/CostRecIcons.asset`
- `Assets/CaptoneUI/Pannels/up.png` / `down.png`

---

## UI/폰트 메모

- 화살표·체크 등: Liberation 호환을 위해 `→` → `->`, `✓` → `*` 등 ASCII 대체 사용.
