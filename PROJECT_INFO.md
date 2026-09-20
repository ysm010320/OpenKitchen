# Block-Block — PROJECT_INFO

Unity 프로젝트. 위저드(`BlockEditorWizard`)로 시뮬레이션 설정을 만들고 `WizardSimulationCompiler`가 `CommandData` JSON으로 컴파일한다. VCS는 Unity Version Control 우선(Git 커밋은 요청 시에만).

계획서·에이전트 응답은 한글로 작성한다.

---

## 진행 상황 (2026-09-20)

워크스페이스 tip은 `/main`. UI_test 작업은 **cs:116**에서 `/main`에 합쳐졌다.

### UI_test → /main 반영 (완료, **cs:116**)

`/main/debug_sumin/UI_test`(**cs:115**, 이미 main cs:108 머지 포함)를 `/main`에 합침. Ingred / CostFloor / Audio / Wizard + 시뮬(cs:114에서 들어온 TableOrders·UI)이 `/main`에 있다. `_Recovery`·플랜 md·빌드 잔여·로컬 위저드 스케일러 시도는 넣지 않음.

### 메인메뉴 카메라 (완료, **cs:117**)

`HybridVRUIBootstrap`: 메인메뉴에서 `XR Origin`을 끄고, World Space 캔버스의 `worldCamera` / 이름 `Main Camera`만 사용(XR 자식 제외). `stereoTargetEye = None`, URP `allowXRRendering = false`. 씬 좌표는 안 바꿈. Incoming Changes로 cs:116만 받으면 어긋나 보였던 이유 — 이 수정이 그때 체크인되지 않았음.

### Ingred 패널 ↔ 메뉴 버튼 매핑 (완료)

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

한계: 빠진 양념·기름만큼 실제 원가보다 낮게 나옴. 기타 재료비 칸·카테고리별 원가율 override 없음.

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
- 메뉴 이름 칸 한글 IME+Backspace `ArgumentOutOfRangeException`: `Menu_InputField` 11자 제한이 원인이었음 → 제한 해제(`characterLimit=0`)·rich text 끔. 이름 입력 중에는 가격 추천을 돌리지 않고, 블록 메뉴 반영은 디바운스.
- 카탈로그 115개로 요리 재료를 다 못 넣음 → CostFloor는 입력 재료 기준.
- 원가율 0.30은 표시만. 유저 편집·카테고리 override 없음.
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

### 인구·핵심고객층 설계 합의 (미구현)

코드는 아직 20~50대 합. 아래는 2026-09-19에 정한 다음 규칙이다. N은 **3%p**로 고정(나이대별 N은 보류).

- 행정동 단위 조회, 전국은 지역 선택이 아니라 비교 기준 (`GET /population/national`)
- 핵심 기본: **20~60대** 항상
- 추가: 0·10·70·80·90·100세+ 중 `(동비율 − 전국비율) ≥ 3%p`인 밴드만
- 전국 API 실패 시 20~60대만. 과다 1~4위 교체안·시도 목록에 전국 넣기는 쓰지 않음
- `dongCodeMap.json` 3149개. **광주광역시·전라남도 없음.** national은 보유 동 합산(통계청 전국 아님)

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
- `dongCodeMap.json`에 광주광역시·전라남도가 없어 전국 합산(`national`)도 그 두 시도가 빠진 값이다.

### 이전에 완료된 UI/위저드 항목 (요약)

- 7/7 불만 메시지 NRE 수정, 인구 없을 때 `PopulationNoticeOverlay` 알림
- 인구 API 실패 문구: `"인구를 불러올 수 없습니다."`
- ResultScene `Result_Panel` 셸, 위저드 오버레이 폰트 +30% 등

---

## 루트 파일

| 파일 | 역할 |
|------|------|
| `AGENTS.md` | AI 에이전트용 Unity 작업 가이드 |
| `ignore.conf` | Unity Version Control(Plastic) 무시 목록 |
| `Block-Block.slnx` | IDE 솔루션(여러 `.csproj` 묶음) |
| `PROJECT_INFO.md` | 본 프로젝트 작업·구조 메모 |
| `ingred_guide.md` | 원자재 시세 API 가이드(115품목·응답·지역) |
| `menu_price_recommendation_spec.md` | 메뉴 가격 추천 공식. CostFloor(↑) 구현됨. DemandCeiling(↓) 미구현 |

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

## 인구 API

로컬 DB가 아니라 REST. 클라: `PopulationApiClient` → `GET {baseUrl}/population/{regionCode}`, 헤더 `x-api-key`. 주소·키는 `Assets/Resources/ApiConfig.txt` (로컬 덮어쓰기 `UserSettings/PopulationApiConfig.local.json`).

| 경로 | 용도 |
|------|------|
| `/population/{10자리 행정동코드}` | 선택 동의 인구·나이×성별·가맹점 수 (**현행**) |
| `/population/national` | 보유 동 합산 전국. 드롭다운에 없음. 핵심 비교 기준만 (**합의, 미구현**) |

응답(`PopulationData`): `regionCode`, `regionName`, `totalPopulation`, `malePopulation`, `femalePopulation`, `ageGender`(0대~90대·100세+ 남/여), `restaurantCount`, `updatedAt`.

지역 목록: `Assets/Resources/Population/dongCodeMap.json` **3149** 읍면동. 시도→시군구→읍면동. **광주광역시·전라남도 없음.** national은 이 목록의 합이라 통계청 전국이 아니다.

손님 수(현행): `인구(전체 또는 핵심합) ÷ 해당 동 restaurantCount`, 이후 시간대·요일·날씨 보정.

---

## 손님·보정치

- 소스 모드: 기본(전체 인구) / 핵심고객층 / 직접선택
- **현행 핵심:** `SumCoreAgePopulation` = 20~50대 남+여 합. 개별 나이대 비율은 저장·표시하지 않음
- **다음 핵심 (합의, 미구현):**
  - 기본: 20·30·40·50·**60**대 동 인원. 전국 대비 낮아도 포함
  - 추가 후보: 0·10·70·80·90·100세+
  - 포함: `(동비율 − 전국비율) ≥ 3%p`. 비율 분모는 그 응답의 11밴드 인원 합
  - 상수명 예정: `CoreAgeInclusionThresholdPercentPoints = 3`
  - 전국 API 실패: 추가 없이 20~60대만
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
  - 버튼 위 마우스 휠: `ScrollRectWheelForwarder`로 ScrollRect에 전달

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

**메뉴 복원**: 저장된 `RestaurantMenuCatalog` 항목 수만큼 `Inputs_Panel` 행을 자동 생성한 뒤 채웁니다.

**위치 복원**: `BlockEditorPopulationConnector` — PendingLoad 시 `Start`에서 Apply/Request만 defer, `LoadAll` 완료 후 `RunNormalStartupIfNeeded`. replace-load로 stale Prefs 제거. placeholder(`Option A/B/C`)는 스냅샷·저장에서 제외. 인구 캐시는 `RegionCode`+`PopulationKey` Prefs로 판정. `SaveAll()`은 `FlushLocationToPrefs()` 선행, Location/인구 누락 시 warning.

**메뉴 추가 버튼**: `AddMenu_Button`/`RemoveMenu_Button` 리스너는 `BindMenuRowButtons()`에서 1회만 등록 (`RemoveListener` 후 `AddListener`).

**저장 필수 경로**: BlockEditor에서 **돌아가기** 또는 **적용** (Play Stop은 Prefs→스냅샷 동기화만).

**현재 한계**: 위 「진행 상황」 참고 — `fix_population_load` 적용 완료, Unity 에디터 검증 대기 중.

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

- `Assets/Scripts/UI/BlockEditor/BlockEditorProjectStorage.cs`
- `Assets/Scripts/UI/BlockEditor/BlockEditorSceneBootstrap.cs`
- `Assets/Scripts/UI/BlockEditor/BlockEditorRestaurantProfile.cs`
- `Assets/Scripts/UI/BlockEditor/BlockEditorWizardPanel.cs`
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
