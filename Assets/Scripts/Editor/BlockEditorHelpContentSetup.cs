#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using S = BlockEditorSkinSetup;

/// <summary>
/// MainMenu의 사용법 창(HelpPanel)을 탭별로 넘겨 보는 설명서로 만든다(2026-11-28 탭 4개로 확장).
/// 위쪽 탭(크롬 브라우저처럼 고른 탭이 내용과 이어짐): 시작하기 · 설정값 설명 · 가게 운영 · 조작법.
/// 페이지마다 화면 캡처(Assets/CaptoneUI/Help/*.png, 하이라이트 양식)와 설명을 보여주고,
/// 탭 바꾸기와 넘기기 동작은 런타임 HelpCarousel이 담당한다. 다시 실행하면 기존 설명서를 지우고 새로 만든다.
/// </summary>
internal static class BlockEditorHelpContentSetup
{
    private const string HelpImageFolder = "Assets/CaptoneUI/Help";
    private const float CardWidth = 1240f;
    private const float CardHeight = 720f;

    private sealed class HelpPage
    {
        public readonly string Image;
        public readonly string Title;
        public readonly string Body;
        public HelpPage(string image, string title, string body) { Image = image; Title = title; Body = body; }
    }

    private sealed class HelpTab
    {
        public readonly string Name;
        public readonly HelpPage[] Pages;
        public HelpTab(string name, params HelpPage[] pages) { Name = name; Pages = pages; }
    }

    /// <summary>설정값 설명 탭: 항목 이름은 굵게, 설명은 다음 줄에.</summary>
    private static string Items(params string[] nameAndText)
    {
        var parts = new List<string>();
        for (int i = 0; i + 1 < nameAndText.Length; i += 2)
            parts.Add($"<b>{nameAndText[i]}</b>\n{nameAndText[i + 1]}");
        return string.Join("\n\n", parts);
    }

    private static readonly HelpTab[] Tabs =
    {
        new HelpTab("시작하기",
            new HelpPage("help_1", "시작하기",
                "메인 화면에서 '새로 만들기'를 누르고, '새 식당 만들기'를 펼쳐 시나리오명을 적은 뒤 '영업 시작!'을 눌러요. '프리셋'을 펼쳐 미리 만들어 둔 식당을 고르면 그 설정으로 바로 시작해요. 새 식당은 기존 식당과 따로 저장돼요."),
            new HelpPage("help_2", "식당 위치",
                "왼쪽 패널 위쪽에서 시/도 · 시/군/구 · 읍/면/동을 차례로 고르면 그 지역 인구를 불러와 손님 수 계산에 써요."),
            new HelpPage("help_3", "메뉴 · 재료",
                "메뉴 이름과 가격을 적어요. 메뉴 옆 ≡ 버튼을 누르면 옆에 창이 열리고, '재료' 탭에서 재료와 사용량(g)을 정해요."),
            new HelpPage("help_4", "원가율 · 알림",
                "≡ 버튼으로 연 창의 '원가율' 탭에서 그 메뉴의 원가율을 확인해요. 아래 '알림'에 메뉴 가격과 원가율 안내가 나와요."),
            new HelpPage("help_5", "기본 손님수",
                "모드를 하나 골라요. 매출기반은 지역 백반집 평균 매출로 손님 팀 수를 계산하고, 가게 수준(한산한 편 · 평균 · 잘되는 편)을 고르거나 팀 수를 직접 넣을 수 있어요. 기본·핵심고객층·직접선택은 평일·주말을, 매출기반은 요일을 골라요. 날씨도 함께 골라요. 창 위쪽에 손님 수와 체험 시간이 바로 보여요."),
            new HelpPage("help_6", "시간대",
                "종일, 또는 아침·점심·저녁·심야 중에서 최대 3개까지 고를 수 있어요. 매출기반은 운영시간도 15분 단위로 정할 수 있고, 이 시간이 실제 체험 시간이 돼요. '시간압축'을 켜면 1분을 1초로 줄여 진행하고, 끄면 실제 시간 그대로예요. 운영시간이 다 지나야 끝나요."),
            new HelpPage("help_7", "시뮬레이션",
                "'다음 단계'로 1~5단계(전체 손님 · 주문·결제 · 조리 · 서빙·식사 · 돌발상황)를 차례로 정해요. 5단계에서 '시뮬레이션 테스트'를 누르면 설정한 대로 VR 매장 운영이 시작돼요."),
            new HelpPage("help_8", "저장 · 이어서 진행",
                "위저드 왼쪽 아래 '적용'으로 지금 식당을 저장해요. 메인 화면의 '이어서 진행'을 누르면 마지막으로 실행한 시뮬레이션을 처음부터 다시 실행해요."),
            new HelpPage("help_9", "불러오기 · 식당 관리",
                "'불러오기'에 만든 식당이 모두 보여요. 줄을 누르면 그 식당이 열리고, 왼쪽 ≡를 잡고 위아래로 끌면 순서가 바뀌어요. '삭제'를 누르면 확인 창이 뜨고, 한 번 더 '삭제'를 눌러야 지워져요.")),
        new HelpTab("설정값 설명",
            new HelpPage("help_set_1", "1단계 · 전체 손님", Items(
                "기본 손님수", "기본: 지역 인구를 음식점 수로 나눠 손님 수(명)를 계산해요. 핵심고객층: 20~60대에 전국보다 3%p 이상 많은 0·10·70대 이상을 더해요. 직접선택: 손님 수를 직접 넣어요. 매출기반: 지역 백반집 평균 매출로 팀 수를 계산해요(가게 수준 60·100·150%는 가정).",
                "시간대", "종일 또는 아침·점심·저녁·심야 중 최대 3개. 매출기반은 운영시간(15분 단위)과 시간압축을 정해요.",
                "팀 크기 복수 선택", "들어오는 팀 인원을 1~6명 중에서 골라요. 여러 개면 팀마다 그 안에서 정해져요.",
                "다음 팀 간격", "매출기반은 시간대별 자동 · 평균 간격 · 직접 입력, 다른 모드는 직접 입력이에요.")),
            new HelpPage("help_set_2", "2단계 · 주문 · 결제", Items(
                "주문 방식", "직접 받기: 테이블의 주문 말풍선에 손을 대서 주문을 받아요. 키오스크: 손님이 테이블마다 놓인 태블릿으로 스스로 주문해요.",
                "결제 방식", "카운터 결제: 식사를 마친 손님이 입구 계산대로 와서 카드를 내밀어요. 카드를 받아 결제하고 돌려드려야 나가요. 키오스크: 키오스크에서 이미 결제해서 바로 나가요.",
                "손님 대기시간", "줄에 선 손님이 이 시간 안에 자리를 못 받으면 돌아가요. 시간압축이 켜져 있으면 1분이 1초예요.")),
            new HelpPage("help_set_3", "3단계 · 조리", Items(
                "조리시간", "메뉴마다 조리시간을 정해요.",
                "조리 방식", "자동 조리: 음식이 자동으로 만들어져요. 매장 운영 + 직접 조리: 주방 근처에서 A 버튼으로 헤드셋 너머 실제 주방에 들어가 직접 요리해요. 직접 조리만: 요리에만 집중하고, 주문과 서빙은 화면 버튼으로 처리해요.")),
            new HelpPage("help_set_4", "4단계 · 서빙 · 식사", Items(
                "서빙 방식", "직접 / 셀프 / 자동. 지금은 고른 값만 저장되고, 시뮬레이션에서는 항상 쟁반으로 직접 서빙해요.",
                "메뉴별 식사시간", "음식을 받은 손님이 메뉴마다 얼마나 먹고 나가는지 정해요.")),
            new HelpPage("help_set_5", "5단계 · 돌발상황", Items(
                "대상 손님 · 불만 유형", "지금은 '현재 손님'의 '음식 지연' 불만 하나예요.",
                "발생 확률", "주문마다 한 번씩 불만이 생길지 정해요(10~100%).",
                "제한 시간", "불만 뒤 손님이 더 기다려 주는 시간이에요. 조리시간의 0.25~1배(권장 0.5배) 또는 랜덤. 불만은 조리시간의 약 1.3배가 지나도 음식이 안 나오면 생겨요.",
                "불만 메시지", "손님 말풍선에 나오는 말이에요."))),
        new HelpTab("가게 운영",
            new HelpPage("help_run_1", "손님 도착",
                "손님은 팀으로 가게 앞에 와서 줄을 서고, 한 번에 한 팀씩 문으로 들어와요. '손님 대기시간' 안에 자리가 안 나면 돌아가요."),
            new HelpPage("help_run_2", "착석 · 주문",
                "들어온 팀은 빈 테이블에 자동으로 앉아요. 키오스크 모드면 테이블의 태블릿으로 손님이 주문하고, 직접 받기 모드면 테이블의 주문 말풍선에 손을 대서 주문을 받아요."),
            new HelpPage("help_run_3", "음식 준비 · 서빙",
                "테이블 위 창에 주문 메뉴, 조리 진행(%)과 지금 상태가 보여요. 다 된 음식은 주방 카운터의 쟁반에 담고, 양손 그립으로 손잡이를 잡아 테이블에 내려놓아요. 쟁반을 기울이거나 급하게 움직이면 음식이 쏟아져요. 음식을 받은 손님은 식사시간만큼 먹고 나가요."),
            new HelpPage("help_run_4", "돌발상황",
                "음식이 늦으면 손님 위에 불만 말풍선과 남은 시간이 떠요. 말풍선을 터치해 확인한 뒤, 남은 시간 안에 그 테이블에 음식을 내면 해결이고 넘기면 실패예요."),
            new HelpPage("help_run_5", "상태 창",
                "운영 현황(돌발 해결·실패, 서빙 실패, 테이블별 주문 상태), 키오스크 주문, 매출 창이에요. 왼손 X(또는 ≡, 키보드 H)로 켜고 꺼요."),
            new HelpPage("help_run_6", "결과 보고서",
                "운영시간이 끝나거나 설정 창에서 '시뮬레이션 종료'를 누르면 결과 보고서가 나와요. 주문 · 매출 · 메뉴 · 돌발상황 4쪽이고, A 버튼으로 넘겨요.")),
        new HelpTab("조작법",
            new HelpPage("help_ctl_1", "컨트롤러",
                "왼쪽 스틱으로 이동하고 오른쪽 스틱으로 돌아요. X는 상태 창, Y는 설정 창, B는 종료 확인 창이에요. A는 직접 조리 모드에서 주방에 들어가고 나와요. 트리거로 레이 버튼을 누르고, 그립으로 쟁반을 잡아요."),
            new HelpPage("help_ctl_2", "맨손",
                "왼손 손바닥을 얼굴 쪽으로 보이고 엄지·검지를 모으면 상태 창, 엄지·중지를 모으면 설정 창이 열려요. 손에서 나온 레이로 버튼을 겨누고 엄지·검지를 모으면 눌러요. 엄지로 검지 옆면을 탭하면 텔레포트, 앞뒤로 쓸면 한 걸음, 좌우로 쓸면 회전해요."),
            new HelpPage("help_ctl_3", "설정 창",
                "Y 버튼이나 왼손 엄지·중지로 열어요. 화면 모드, 창 배치, 컨트롤러 회전(끊어서/부드럽게)과 이동 방식(스틱/텔레포트), 눈높이 다시 맞추기, 시뮬레이션 종료가 있어요. 앉거나 일어선 뒤에는 '다시 맞추기'를 눌러 손님 눈높이에 맞춰요."),
            new HelpPage("help_ctl_4", "PC 키보드",
                "헤드셋 없이 PC에서 할 때 써요. WASD(또는 방향키)로 이동, Q/E로 회전, H로 상태 창, Esc로 종료 확인 창, Space(또는 클릭)로 대화를 넘겨요.")),
    };

    [MenuItem("Tools/Block Editor/사용법 설명서 만들기 (MainMenu)")]
    private static void Apply()
    {
        Scene scene = SceneManager.GetActiveScene();
        Transform canvas = GameObject.Find("Canvas")?.transform;
        Transform help = canvas != null ? canvas.Find("HelpPanel") : null;
        Transform card = help != null ? help.Find("PanelBackground") : null;
        if (scene.name != "MainMenu" || card == null)
        {
            Debug.LogWarning("[사용법] MainMenu 씬의 HelpPanel/PanelBackground를 찾지 못했습니다.");
            return;
        }

        RenameCustomLabel(canvas);

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/CaptoneUI/Fonts/NotoSansKR-Regular SDF.asset");
        Sprite fill8 = S.EnsureSprite("round_fill_r8", 8, 0);
        Sprite ring8 = S.EnsureSprite("round_ring_r8_1", 8, 1);
        Sprite fill6 = S.EnsureSprite("round_fill_r6", 6, 0);
        Sprite ring6 = S.EnsureSprite("round_ring_r6_1", 6, 1);

        RectTransform cardRect = (RectTransform)card;
        Undo.RecordObject(cardRect, "사용법");
        cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(CardWidth, CardHeight);
        cardRect.anchoredPosition = new Vector2(cardRect.anchoredPosition.x, -20f);

        RectTransform title = (RectTransform)card.Find("Text_Title");
        if (title != null)
        {
            Undo.RecordObject(title, "사용법");
            title.anchorMin = title.anchorMax = new Vector2(0f, 1f);
            title.pivot = new Vector2(0f, 1f);
            title.sizeDelta = new Vector2(600f, 56f);
            title.anchoredPosition = new Vector2(40f, -26f);
            TMP_Text titleText = title.GetComponent<TMP_Text>();
            titleText.text = "사용 방법";
            titleText.fontSize = 34f;
            titleText.color = WizardSkin.Ink;
            titleText.fontStyle = FontStyles.Bold;
            titleText.alignment = TextAlignmentOptions.MidlineLeft;
            EditorUtility.SetDirty(titleText);
        }

        Transform placeholder = card.Find("Image_Help1");
        if (placeholder != null) placeholder.gameObject.SetActive(false);

        foreach (string old in new[] { "HelpSubtitle", "HelpContent", "HelpPages", "HelpNav",
                     "Button_Help_Close", "HelpDivider", "HelpTabBar" })
        {
            Transform existing = card.Find(old);
            if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
        }
        HelpCarousel oldCarousel = card.GetComponent<HelpCarousel>();
        if (oldCarousel != null) Undo.DestroyObjectImmediate(oldCarousel);

        // 카드 바탕색: 고른 탭을 이 색으로 칠해 탭과 내용이 한 장처럼 이어지게 한다.
        Image cardImage = card.GetComponent<Image>();
        Color cardColor = cardImage != null ? cardImage.color : (Color)WizardSkin.Surface;

        // ---------- 탭 막대 (크롬 브라우저처럼) ----------
        // 회색 막대 위에 탭을 놓고, 고른 탭만 카드 색으로 칠한다. 탭은 막대 아래로 조금 내려와
        // 아래쪽 둥근 모서리가 카드 바탕에 묻히므로 고른 탭과 내용 사이에 경계가 보이지 않는다.
        const float tabBarTop = 92f;
        const float tabBarHeight = 52f;
        RectTransform tabBar = NewRect("HelpTabBar", card);
        tabBar.anchorMin = new Vector2(0f, 1f);
        tabBar.anchorMax = new Vector2(1f, 1f);
        tabBar.pivot = new Vector2(0.5f, 1f);
        tabBar.offsetMin = new Vector2(40f, -tabBarTop - tabBarHeight);
        tabBar.offsetMax = new Vector2(-40f, -tabBarTop);
        tabBar.gameObject.AddComponent<Image>();
        S.Panel(tabBar, fill8, WizardSkin.SubSurface);
        tabBar.GetComponent<Image>().raycastTarget = false;

        var tabButtons = new List<Button>();
        var tabBackgrounds = new List<Image>();
        var tabLabels = new List<TMP_Text>();
        const float tabWidth = 220f;
        const float tabGap = 4f;
        const float tabSink = 12f;
        for (int t = 0; t < Tabs.Length; t++)
        {
            RectTransform tab = NewRect($"Tab_{t + 1}", tabBar);
            tab.anchorMin = tab.anchorMax = new Vector2(0f, 0f);
            tab.pivot = new Vector2(0f, 0f);
            tab.sizeDelta = new Vector2(tabWidth, tabBarHeight - 8f + tabSink);
            tab.anchoredPosition = new Vector2(8f + t * (tabWidth + tabGap), -tabSink);
            Image tabImage = tab.gameObject.AddComponent<Image>();
            tabImage.sprite = fill8;
            tabImage.type = Image.Type.Sliced;
            tabImage.color = t == 0 ? cardColor : new Color(1f, 1f, 1f, 0f);
            // 버튼 색 변화(눌림·선택 회색)를 끈다. 켜 두면 고른 탭이 회색 둥근 버튼으로 드러나 탭처럼 안 보인다.
            Button tabButton = tab.gameObject.AddComponent<Button>();
            tabButton.targetGraphic = tabImage;
            tabButton.transition = Selectable.Transition.None;
            Navigation nav0 = tabButton.navigation;
            nav0.mode = Navigation.Mode.None;
            tabButton.navigation = nav0;

            TMP_Text tabLabel = NewText("Text", tab, font, Tabs[t].Name, 20f,
                t == 0 ? WizardSkin.Ink : WizardSkin.InkSub, t == 0 ? FontStyles.Bold : FontStyles.Normal);
            tabLabel.alignment = TextAlignmentOptions.Center;
            Stretch(tabLabel.rectTransform);
            tabLabel.rectTransform.offsetMin = new Vector2(0f, tabSink);

            tabButtons.Add(tabButton);
            tabBackgrounds.Add(tabImage);
            tabLabels.Add(tabLabel);
        }

        // ---------- 페이지 ----------
        RectTransform pagesRoot = NewRect("HelpPages", card);
        pagesRoot.anchorMin = Vector2.zero;
        pagesRoot.anchorMax = Vector2.one;
        pagesRoot.offsetMin = new Vector2(40f, 96f);
        pagesRoot.offsetMax = new Vector2(-40f, -tabBarTop - tabBarHeight - 20f);

        var tabPages = new List<List<GameObject>>();
        int maxPages = 0;
        for (int t = 0; t < Tabs.Length; t++)
        {
        var pages = new List<GameObject>();
        HelpPage[] steps = Tabs[t].Pages;
        maxPages = Mathf.Max(maxPages, steps.Length);
        for (int i = 0; i < steps.Length; i++)
        {
            RectTransform page = NewRect($"Tab{t + 1}_Page_{i + 1}", pagesRoot);
            Stretch(page);

            // 왼쪽: 실제 화면 캡처(16:9). 누르면 다음 페이지.
            RectTransform shot = NewRect("Screenshot", page);
            shot.anchorMin = new Vector2(0f, 0.5f);
            shot.anchorMax = new Vector2(0f, 0.5f);
            shot.pivot = new Vector2(0f, 0.5f);
            shot.sizeDelta = new Vector2(704f, 396f);
            shot.anchoredPosition = Vector2.zero;
            Image shotImage = shot.gameObject.AddComponent<Image>();
            shotImage.sprite = LoadHelpSprite(steps[i].Image);
            shotImage.color = shotImage.sprite != null ? Color.white : (Color)WizardSkin.SubSurface;
            shotImage.preserveAspect = true;
            Button shotButton = shot.gameObject.AddComponent<Button>();
            shotButton.targetGraphic = shotImage;
            S.Tint(shotButton);
            S.Border(shot, ring8, WizardSkin.Line);

            // 오른쪽: 단계 번호 + 제목 + 설명
            RectTransform info = NewRect("Info", page);
            info.anchorMin = new Vector2(0f, 0f);
            info.anchorMax = new Vector2(1f, 1f);
            info.offsetMin = new Vector2(732f, 0f);
            info.offsetMax = Vector2.zero;

            TMP_Text stepLabel = NewText("StepLabel", info, font, $"STEP {i + 1:00}", 16f,
                WizardSkin.Blue, FontStyles.Bold);
            stepLabel.characterSpacing = 8f;
            PlaceTop(stepLabel.rectTransform, 24f, 26f);

            TMP_Text stepTitle = NewText("Title", info, font, steps[i].Title, 28f, WizardSkin.Ink, FontStyles.Bold);
            PlaceTop(stepTitle.rectTransform, 56f, 44f);

            // 본문: 모든 페이지가 같은 크기(19)·줄 간격. 글이 칸보다 길면 마우스 휠·드래그로 스크롤한다.
            RectTransform bodyScroll = NewRect("BodyScroll", info);
            bodyScroll.anchorMin = new Vector2(0f, 0f);
            bodyScroll.anchorMax = new Vector2(1f, 1f);
            bodyScroll.offsetMin = new Vector2(0f, 40f);
            bodyScroll.offsetMax = new Vector2(0f, -116f);
            Image scrollHit = bodyScroll.gameObject.AddComponent<Image>();
            scrollHit.color = new Color(1f, 1f, 1f, 0f);
            bodyScroll.gameObject.AddComponent<RectMask2D>();

            TMP_Text body = NewText("Body", bodyScroll, font, steps[i].Body, 19f, WizardSkin.InkSub, FontStyles.Normal);
            body.richText = true;
            body.alignment = TextAlignmentOptions.TopLeft;
            body.lineSpacing = 12f;
            body.enableAutoSizing = false;
            RectTransform bodyRect = body.rectTransform;
            bodyRect.anchorMin = new Vector2(0f, 1f);
            bodyRect.anchorMax = new Vector2(1f, 1f);
            bodyRect.pivot = new Vector2(0.5f, 1f);
            bodyRect.offsetMin = new Vector2(0f, 0f);
            bodyRect.offsetMax = new Vector2(-14f, 0f);
            ContentSizeFitter fitter = body.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 가는 세로 스크롤 막대: 글이 넘칠 때만 보인다.
            RectTransform bar = NewRect("Scrollbar", bodyScroll);
            bar.anchorMin = new Vector2(1f, 0f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(1f, 0.5f);
            bar.sizeDelta = new Vector2(6f, 0f);
            bar.anchoredPosition = Vector2.zero;
            Image barImage = bar.gameObject.AddComponent<Image>();
            barImage.sprite = EnsurePill();
            barImage.type = Image.Type.Sliced;
            barImage.color = WizardSkin.SubSurface;
            RectTransform handle = NewRect("Handle", bar);
            Stretch(handle);
            Image handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.sprite = EnsurePill();
            handleImage.type = Image.Type.Sliced;
            handleImage.color = WizardSkin.Mute;
            Scrollbar scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;

            ScrollRect scroll = bodyScroll.gameObject.AddComponent<ScrollRect>();
            scroll.content = bodyRect;
            scroll.viewport = bodyScroll;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            TMP_Text tip = NewText("Tip", info, font, "화면을 클릭하면 다음 설명으로 넘어가요.", 14f,
                WizardSkin.Mute, FontStyles.Normal);
            tip.rectTransform.anchorMin = new Vector2(0f, 0f);
            tip.rectTransform.anchorMax = new Vector2(1f, 0f);
            tip.rectTransform.pivot = new Vector2(0f, 0f);
            tip.rectTransform.offsetMin = new Vector2(0f, 6f);
            tip.rectTransform.offsetMax = new Vector2(0f, 30f);

            page.gameObject.SetActive(t == 0 && i == 0);
            pages.Add(page.gameObject);
        }
        tabPages.Add(pages);
        }

        // ---------- 아래 넘기기 막대 ----------
        RectTransform nav = NewRect("HelpNav", card);
        nav.anchorMin = new Vector2(0f, 0f);
        nav.anchorMax = new Vector2(1f, 0f);
        nav.pivot = new Vector2(0.5f, 0f);
        nav.offsetMin = new Vector2(40f, 26f);
        nav.offsetMax = new Vector2(-40f, 78f);

        Button prev = NavButton("Button_Prev", nav, font, "‹  이전", false, fill8, ring8, out _);
        RectTransform prevRect = (RectTransform)prev.transform;
        prevRect.anchorMin = prevRect.anchorMax = new Vector2(0f, 0.5f);
        prevRect.pivot = new Vector2(0f, 0.5f);
        prevRect.sizeDelta = new Vector2(170f, 50f);
        prevRect.anchoredPosition = Vector2.zero;

        Button next = NavButton("Button_Next", nav, font, "다음  ›", true, fill8, ring8, out TMP_Text nextLabel);
        RectTransform nextRect = (RectTransform)next.transform;
        nextRect.anchorMin = nextRect.anchorMax = new Vector2(1f, 0.5f);
        nextRect.pivot = new Vector2(1f, 0.5f);
        nextRect.sizeDelta = new Vector2(170f, 50f);
        nextRect.anchoredPosition = Vector2.zero;

        RectTransform dotsRoot = NewRect("Dots", nav);
        dotsRoot.anchorMin = dotsRoot.anchorMax = new Vector2(0.5f, 0.5f);
        dotsRoot.sizeDelta = new Vector2(240f, 12f);
        dotsRoot.anchoredPosition = new Vector2(0f, 10f);
        HorizontalLayoutGroup dotsLayout = dotsRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
        dotsLayout.spacing = 8f;
        dotsLayout.childAlignment = TextAnchor.MiddleCenter;
        dotsLayout.childControlWidth = false;
        dotsLayout.childControlHeight = false;
        // 점은 페이지가 가장 많은 탭만큼 만들고, 탭마다 쓰지 않는 점은 HelpCarousel 이 숨긴다.
        var dots = new List<Image>();
        for (int i = 0; i < maxPages; i++)
        {
            RectTransform dot = NewRect($"Dot_{i + 1}", dotsRoot);
            dot.sizeDelta = new Vector2(i == 0 ? 26f : 10f, 10f);
            Image dotImage = dot.gameObject.AddComponent<Image>();
            dotImage.sprite = EnsurePill();
            dotImage.type = Image.Type.Sliced;
            dotImage.color = i == 0 ? (Color)WizardSkin.Blue : WizardSkin.Line;
            dotImage.raycastTarget = false;
            dots.Add(dotImage);
        }

        TMP_Text pageLabel = NewText("PageLabel", nav, font, $"1 / {tabPages[0].Count}", 15f,
            WizardSkin.InkSub, FontStyles.Normal);
        pageLabel.alignment = TextAlignmentOptions.Center;
        RectTransform pageRect = pageLabel.rectTransform;
        pageRect.anchorMin = pageRect.anchorMax = new Vector2(0.5f, 0.5f);
        pageRect.sizeDelta = new Vector2(200f, 22f);
        pageRect.anchoredPosition = new Vector2(0f, -14f);

        // 닫기 버튼(오른쪽 위). 동작은 MainMenuManager가 연결한다.
        RectTransform close = NewRect("Button_Help_Close", card);
        close.anchorMin = close.anchorMax = new Vector2(1f, 1f);
        close.pivot = new Vector2(1f, 1f);
        close.sizeDelta = new Vector2(44f, 44f);
        close.anchoredPosition = new Vector2(-24f, -24f);
        close.gameObject.AddComponent<Image>();
        close.gameObject.AddComponent<Button>();
        S.Panel(close, fill6, WizardSkin.SubSurface);
        S.Border(close, ring6, WizardSkin.Line);
        S.Tint(close.GetComponent<Button>());
        TMP_Text x = NewText("Text", close, font, "×", 28f, WizardSkin.InkSub, FontStyles.Bold);
        x.alignment = TextAlignmentOptions.Center;
        Stretch(x.rectTransform);

        // 넘기기 동작 연결(직렬화 필드)
        HelpCarousel carousel = Undo.AddComponent<HelpCarousel>(card.gameObject);
        SerializedObject so = new SerializedObject(carousel);
        SerializedProperty tabsProp = so.FindProperty("tabs");
        tabsProp.arraySize = Tabs.Length;
        for (int t = 0; t < Tabs.Length; t++)
        {
            SerializedProperty tabProp = tabsProp.GetArrayElementAtIndex(t);
            tabProp.FindPropertyRelative("button").objectReferenceValue = tabButtons[t];
            tabProp.FindPropertyRelative("background").objectReferenceValue = tabBackgrounds[t];
            tabProp.FindPropertyRelative("label").objectReferenceValue = tabLabels[t];
            SetArray(tabProp.FindPropertyRelative("pages"), tabPages[t].ConvertAll(p => (Object)p));
        }
        so.FindProperty("activeTabColor").colorValue = cardColor;
        so.FindProperty("previousButton").objectReferenceValue = prev;
        so.FindProperty("nextButton").objectReferenceValue = next;
        so.FindProperty("nextLabel").objectReferenceValue = nextLabel;
        so.FindProperty("pageLabel").objectReferenceValue = pageLabel;
        SetArray(so.FindProperty("dots"), dots.ConvertAll(d => (Object)d));
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        int total = 0;
        foreach (List<GameObject> p in tabPages) total += p.Count;
        Debug.Log($"[사용법] 탭 {Tabs.Length}개, 설명 {total}장과 넘기기 버튼을 만들고 씬을 저장했습니다.");
    }

    /// <summary>새로 만들기 창의 'Custom' 머리말을 '새 식당 만들기'로 바꾼다.</summary>
    private static void RenameCustomLabel(Transform canvas)
    {
        foreach (TMP_Text label in canvas.GetComponentsInChildren<TMP_Text>(true))
        {
            if (label.text.Trim() != "Custom") continue;
            Undo.RecordObject(label, "사용법");
            label.text = "새 식당 만들기";
            EditorUtility.SetDirty(label);
        }
    }

    private static Sprite LoadHelpSprite(string fileName)
    {
        string path = $"{HelpImageFolder}/{fileName}.png";
        if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
            importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Sprite EnsurePill() => S.EnsureSprite("round_fill_r5", 5, 0);

    private static Button NavButton(string name, Transform parent, TMP_FontAsset font, string label,
        bool primary, Sprite fill, Sprite ring, out TMP_Text text)
    {
        RectTransform rect = NewRect(name, parent);
        rect.gameObject.AddComponent<Image>();
        Button button = rect.gameObject.AddComponent<Button>();
        S.Panel(rect, fill, primary ? WizardSkin.Blue : WizardSkin.Surface);
        if (!primary) S.Border(rect, ring, WizardSkin.Line);
        S.Tint(button);
        text = NewText("Text", rect, font, label, 19f, primary ? WizardSkin.Surface : WizardSkin.Ink,
            FontStyles.Bold);
        text.alignment = TextAlignmentOptions.Center;
        Stretch(text.rectTransform);
        return button;
    }

    private static void SetArray(SerializedProperty property, List<Object> values)
    {
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        Undo.RegisterCreatedObjectUndo(go, "사용법");
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static TMP_Text NewText(string name, Transform parent, TMP_FontAsset font, string value,
        float size, Color color, FontStyles style)
    {
        RectTransform rect = NewRect(name, parent);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.fontStyle = style;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    private static void PlaceTop(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.offsetMin = new Vector2(0f, -top - height);
        rect.offsetMax = new Vector2(0f, -top);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
#endif
