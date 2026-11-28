using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 사용법 창의 설명 페이지를 한 장씩 넘겨 보여준다.
/// 위쪽 탭(크롬 브라우저처럼 고른 탭이 아래 내용과 이어짐)으로 묶음을 고르고(2026-11-28),
/// 이전/다음 버튼, 화면 캡처 클릭(다음), 아래 점 표시로 그 탭 안의 페이지를 넘긴다.
/// 창이 열릴 때마다 첫 탭의 첫 페이지부터 보여준다.
/// </summary>
public sealed class HelpCarousel : MonoBehaviour
{
    [Serializable]
    public sealed class Tab
    {
        public Button button;
        public Image background;
        public TMP_Text label;
        public GameObject[] pages;
    }

    [SerializeField] private Tab[] tabs;
    // 고른 탭 바탕색. 사용법 카드 바탕과 같아야 탭과 내용이 한 장처럼 이어져 보인다(만드는 도구가 넣어 줌).
    [SerializeField] private Color activeTabColor = WizardSkin.Surface;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private TMP_Text nextLabel;
    [SerializeField] private TMP_Text pageLabel;
    [SerializeField] private Image[] dots;

    private int tabIndex;
    private int index;
    private bool bound;

    private GameObject[] Pages => tabs != null && tabs.Length > 0 ? tabs[tabIndex].pages : null;

    private void OnEnable()
    {
        Bind();
        ShowTab(0);
    }

    private void Bind()
    {
        if (bound) return;
        bound = true;

        if (previousButton != null)
        {
            previousButton.onClick.AddListener(Previous);
            AudioManager.BindButtonClick(previousButton);
        }
        if (nextButton != null)
        {
            nextButton.onClick.AddListener(Next);
            AudioManager.BindButtonClick(nextButton);
        }
        if (tabs == null) return;

        for (int t = 0; t < tabs.Length; t++)
        {
            int captured = t;
            if (tabs[t].button != null)
            {
                tabs[t].button.onClick.AddListener(() => ShowTab(captured));
                AudioManager.BindButtonClick(tabs[t].button);
            }

            // 화면 캡처를 눌러도 다음 설명으로 넘어간다.
            if (tabs[t].pages == null) continue;
            foreach (GameObject page in tabs[t].pages)
            {
                if (page == null) continue;
                Transform shot = page.transform.Find("Screenshot");
                Button shotButton = shot != null ? shot.GetComponent<Button>() : null;
                if (shotButton != null) shotButton.onClick.AddListener(Next);
            }
        }
    }

    public void ShowTab(int newTab)
    {
        if (tabs == null || tabs.Length == 0) return;
        tabIndex = Mathf.Clamp(newTab, 0, tabs.Length - 1);

        for (int t = 0; t < tabs.Length; t++)
        {
            bool on = t == tabIndex;
            if (tabs[t].pages != null)
                foreach (GameObject page in tabs[t].pages)
                    if (page != null && !on) page.SetActive(false);

            // 고른 탭: 아래 내용과 같은 흰 바탕 + 진한 글자. 나머지: 바탕 없이 흐린 글자.
            if (tabs[t].background != null)
                tabs[t].background.color = on ? activeTabColor : new Color(1f, 1f, 1f, 0f);
            if (tabs[t].label != null)
            {
                tabs[t].label.color = on ? (Color)WizardSkin.Ink : WizardSkin.InkSub;
                tabs[t].label.fontStyle = on ? FontStyles.Bold : FontStyles.Normal;
            }
        }

        Show(0);
    }

    public void Next()
    {
        GameObject[] pages = Pages;
        if (pages == null || pages.Length == 0) return;
        Show(index + 1 >= pages.Length ? 0 : index + 1);
    }

    public void Previous()
    {
        GameObject[] pages = Pages;
        if (pages == null || pages.Length == 0) return;
        Show(Mathf.Max(0, index - 1));
    }

    private void Show(int newIndex)
    {
        GameObject[] pages = Pages;
        if (pages == null || pages.Length == 0) return;
        index = Mathf.Clamp(newIndex, 0, pages.Length - 1);

        for (int i = 0; i < pages.Length; i++)
            if (pages[i] != null) pages[i].SetActive(i == index);

        // 긴 설명은 스크롤되므로, 페이지를 열 때마다 맨 위부터 보여 준다.
        if (pages[index] != null)
        {
            ScrollRect scroll = pages[index].GetComponentInChildren<ScrollRect>(true);
            if (scroll != null)
            {
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = 1f;
            }
        }

        bool last = index == pages.Length - 1;
        if (previousButton != null) previousButton.interactable = index > 0;
        if (nextLabel != null) nextLabel.text = last ? "처음으로" : "다음  ›";
        if (pageLabel != null) pageLabel.text = $"{index + 1} / {pages.Length}";

        if (dots == null) return;
        for (int i = 0; i < dots.Length; i++)
        {
            if (dots[i] == null) continue;
            // 탭마다 페이지 수가 달라 쓰지 않는 점은 숨긴다.
            dots[i].gameObject.SetActive(i < pages.Length);
            dots[i].color = i == index ? (Color)WizardSkin.Blue : WizardSkin.Line;
            dots[i].rectTransform.sizeDelta = new Vector2(i == index ? 26f : 10f, 10f);
        }
    }
}
