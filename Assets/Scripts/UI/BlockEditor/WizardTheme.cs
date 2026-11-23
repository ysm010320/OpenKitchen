using Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 위저드(설정 화면) 전용 색 묶음입니다(2026-11-23, DESIGN_SYSTEM.md 기준).
/// 예전 WizardSkin 색과 이름을 같게 두고, 값은 시뮬레이션 HUD 색 역할(HudTheme)에서 가져옵니다.
/// 그래서 밝게/어둡게 설정(메인메뉴 설정·시뮬레이션 설정 창에서 바꿈)을 따라갑니다.
/// 메인메뉴는 아직 WizardSkin 색을 그대로 씁니다. 모양(둥근 모서리·테두리·눌림)은 계속 WizardSkin 이 맡습니다.
/// </summary>
public static class WizardTheme
{
    private static bool Dark => HudTheme.IsDark;

    /// <summary>화면 바탕(카드 뒤).</summary>
    public static Color Page => Dark ? Hex(0x1E1E1C) : Hex(0xE4E2DA);
    /// <summary>카드 바탕. PC 화면에서는 뒤가 비치지 않게 불투명으로 씁니다.</summary>
    public static Color Surface => Opaque(HudTheme.Get(HudTheme.Role.Surface));
    /// <summary>입력 칸·값 상자·안 고른 선택지 바탕.</summary>
    public static Color Field => HudTheme.Get(HudTheme.Role.Row);
    public static Color SubSurface => HudTheme.Get(HudTheme.Role.Row);
    public static Color Option => HudTheme.Get(HudTheme.Role.Row);
    public static Color Row => HudTheme.Get(HudTheme.Role.Row);
    public static Color Line => HudTheme.Get(HudTheme.Role.Line);
    public static Color LineStrong => HudTheme.Get(HudTheme.Role.Line);
    public static Color Ink => HudTheme.Get(HudTheme.Role.Text);
    public static Color InkSub => HudTheme.Get(HudTheme.Role.TextSub);
    public static Color Mute => HudTheme.Get(HudTheme.Role.TextSub);
    public static Color Title => HudTheme.Get(HudTheme.Role.Title);
    /// <summary>고른 항목·주 버튼 바탕. 글자 색으로 쓰면 강조 글자가 됩니다.</summary>
    public static Color Blue => HudTheme.Get(HudTheme.Role.AccentFill);
    public static Color OnBlue => HudTheme.Get(HudTheme.Role.OnAccent);
    public static Color BlueDeep => HudTheme.Get(HudTheme.Role.OnInfo);
    /// <summary>안내 상자 바탕.</summary>
    public static Color BlueSoft => HudTheme.Get(HudTheme.Role.InfoFill);
    /// <summary>강조 숫자·진행 막대.</summary>
    public static Color Number => HudTheme.Get(HudTheme.Role.Number);
    /// <summary>오류 글자·빼기 버튼. 밝게/어둡게 바탕 모두에서 보이는 빨강.</summary>
    public static Color Red => Hex(0xE24B4A);
    public static Color RedSoft => HudTheme.Get(HudTheme.Role.DangerFill);
    public static Color OnRedSoft => HudTheme.Get(HudTheme.Role.OnDanger);
    public static Color Dim => new Color32(13, 20, 33, 170);

    /// <summary>예전 단계별 색 대신 한 가지 강조색(Number)을 씁니다.</summary>
    public static Color StepAccent(int step) => Number;

    /// <summary>바탕색 위에서 잘 읽히는 글자 색(밝은 바탕엔 진한 글자, 어두운 바탕엔 밝은 글자).</summary>
    public static Color TextOn(Color fill)
    {
        float luminance = 0.2126f * fill.r + 0.7152f * fill.g + 0.0722f * fill.b;
        return luminance > 0.5f ? Hex(0x2C2C2A) : Hex(0xF1EFE8);
    }

    /// <summary>선택지 버튼을 고름/안 고름으로 칠하고, 안의 글자도 바탕에 맞는 색으로 바꿉니다.</summary>
    public static void PaintOption(Image image, bool selected)
    {
        PaintFill(image, selected ? Blue : Option);
    }

    /// <summary>버튼 바탕색을 바꾸고 안의 글자 색도 바탕에 맞춥니다.</summary>
    public static void PaintFill(Image image, Color fill)
    {
        if (image == null) return;
        image.color = fill;
        Color text = TextOn(fill);
        foreach (TMP_Text label in image.GetComponentsInChildren<TMP_Text>(true))
        {
            // 버튼 안에 또 다른 바탕(입력 칸 등)이 있으면 그 안 글자는 건드리지 않습니다.
            Image owner = label.GetComponentInParent<Image>();
            if (owner == image || owner == null) label.color = text;
        }
    }

    /// <summary>
    /// 씬에 미리 만들어 둔 왼쪽 패널(식당 이름·위치·메뉴)과 재료 패널을 지금 테마 색·게임 글꼴로 칠합니다.
    /// 예전에는 에디터 도구(BlockEditorSkinSetup)가 밝은 색을 씬에 저장해 두었는데,
    /// 어둡게 모드를 고를 수 있게 되면서 실행할 때 칠합니다. 메뉴·재료 줄을 복제하기 전에 부릅니다.
    /// </summary>
    public static void ApplyToScenePanels(Transform canvas)
    {
        if (canvas == null) return;

        Transform left = canvas.Find("Left_Panel");
        if (left != null)
        {
            Card(left);
            // 왼쪽 패널은 화면 가장자리에 붙은 옆 막대라 둥근 모서리를 쓰면 모서리마다 빈틈이 보입니다. 각지게 그립니다.
            Image leftImage = left.GetComponent<Image>();
            if (leftImage != null)
            {
                leftImage.sprite = null;
                leftImage.type = Image.Type.Simple;
            }

            // 메뉴 줄 옆 재료 인덱스 탭: 모양·테두리는 원래 그림(ingred_button_survey) 그대로,
            // 색만 테마에 맞춘 그림(바탕 Row, 테두리·줄 Number)으로 바꿉니다.
            Sprite tab = Resources.Load<Sprite>(Dark ? "UI/IngredTab_Dark" : "UI/IngredTab_Light");
            if (tab != null)
            {
                foreach (Transform child in left.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name != "Ingred_Button") continue;
                    Image tabImage = child.GetComponent<Image>();
                    if (tabImage != null) tabImage.sprite = tab;
                }
            }

            Transform name = left.Find("RestaurantName_InputField");
            if (name != null)
            {
                Fill(name, Field);
                BorderColor(name, Line);
                InputColors(name.GetComponent<TMP_InputField>());
            }

            Transform location = left.Find("Location_Panel");
            if (location != null)
            {
                Fill(location, Surface);
                BorderColor(location, Color.clear);
                TextColor(location.Find("Location_Text (TMP)"), Ink);
                foreach (TMP_Dropdown dropdown in location.GetComponentsInChildren<TMP_Dropdown>(true))
                    DropdownColors(dropdown);
            }

            Transform menu = left.Find("Menu_Panel");
            if (menu != null)
            {
                Fill(menu, Surface);
                BorderColor(menu, Color.clear);
                foreach (TMP_InputField input in menu.GetComponentsInChildren<TMP_InputField>(true))
                {
                    Fill(input.transform, Field);
                    BorderColor(input.transform, Color.clear);
                    InputColors(input);
                }
                foreach (TMP_Text text in menu.GetComponentsInChildren<TMP_Text>(true))
                    if (text.name.StartsWith("Won_Text")) text.color = InkSub;
                ChipButton(menu.Find("RemoveMenu_Button"), RedSoft, OnRedSoft);
                ChipButton(menu.Find("AddMenu_Button"), Row, Number);
                TextColor(menu.Find("MenuLimitLabel"), InkSub);
            }

            ChipButton(left.Find("ReturnToMainMenu_Button"), Row, Ink);
            ChipButton(left.Find("Apply_Button"), Blue, OnBlue);
        }

        Transform ingredBox = canvas.Find("Ingred_box");
        if (ingredBox != null)
        {
            foreach (Transform panel in ingredBox)
            {
                if (!panel.name.StartsWith("Ingred_Panel")) continue;
                Card(panel);
                foreach (TMP_Dropdown dropdown in panel.GetComponentsInChildren<TMP_Dropdown>(true))
                    DropdownColors(dropdown);
                foreach (TMP_InputField input in panel.GetComponentsInChildren<TMP_InputField>(true))
                {
                    Fill(input.transform, Field);
                    BorderColor(input.transform, Color.clear);
                    InputColors(input);
                }
                foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(true))
                    if (text.name.StartsWith("g_Text")) text.color = InkSub;
                ChipButton(panel.Find("RemoveIngred_Button"), RedSoft, OnRedSoft);
                ChipButton(panel.Find("AddIngred_Button"), Row, Number);
            }
        }

        TMP_FontAsset font = HudWindow.HudFont;
        if (font != null)
        {
            foreach (TMP_Text text in canvas.GetComponentsInChildren<TMP_Text>(true))
                text.font = font;
        }
    }

    private static void Card(Transform target)
    {
        Fill(target, Surface);
        BorderColor(target, Color.clear);
        WizardSkin.NoEffects(target.gameObject);
    }

    private static void Fill(Transform target, Color color)
    {
        Image image = target != null ? target.GetComponent<Image>() : null;
        if (image != null) image.color = color;
    }

    /// <summary>예전 스킨이 붙인 외곽선(SkinBorder)의 색을 바꿉니다. 투명이면 숨깁니다.</summary>
    private static void BorderColor(Transform target, Color color)
    {
        Transform border = target != null ? target.Find("SkinBorder") : null;
        if (border == null) return;
        border.gameObject.SetActive(color.a > 0f);
        Image image = border.GetComponent<Image>();
        if (image != null) image.color = color;
    }

    private static void TextColor(Transform target, Color color)
    {
        TMP_Text text = target != null ? target.GetComponent<TMP_Text>() : null;
        if (text != null) text.color = color;
    }

    private static void InputColors(TMP_InputField input)
    {
        if (input == null) return;
        if (input.textComponent != null) input.textComponent.color = Ink;
        if (input.placeholder is TMP_Text placeholder) placeholder.color = Mute;
        input.caretColor = Ink;
        Color selection = Number;
        selection.a = 0.3f;
        input.selectionColor = selection;
    }

    private static void DropdownColors(TMP_Dropdown dropdown)
    {
        if (dropdown == null) return;
        Fill(dropdown.transform, Field);
        BorderColor(dropdown.transform, Color.clear);
        if (dropdown.captionText != null) dropdown.captionText.color = Ink;
        Transform arrow = dropdown.transform.Find("Arrow");
        if (arrow != null && arrow.GetComponent<Image>() is Image arrowImage) arrowImage.color = InkSub;
        if (dropdown.template != null)
        {
            Fill(dropdown.template, Surface);
            BorderColor(dropdown.template, Line);
            foreach (TMP_Text text in dropdown.template.GetComponentsInChildren<TMP_Text>(true)) text.color = Ink;
            foreach (Toggle toggle in dropdown.template.GetComponentsInChildren<Toggle>(true))
            {
                if (toggle.targetGraphic is Image itemBackground) itemBackground.color = Surface;
            }
        }
    }

    /// <summary>테두리 없는 칩 버튼: 바탕색 + 글자색.</summary>
    private static void ChipButton(Transform target, Color fill, Color text)
    {
        if (target == null) return;
        Fill(target, fill);
        BorderColor(target, Color.clear);
        foreach (TMP_Text label in target.GetComponentsInChildren<TMP_Text>(true)) label.color = text;
    }

    private static Color Opaque(Color color)
    {
        color.a = 1f;
        return color;
    }

    private static Color Hex(int rgb)
    {
        return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
