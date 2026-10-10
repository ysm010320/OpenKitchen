using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 사용법 창의 단계별 설명 페이지를 한 장씩 넘겨 보여준다.
/// 이전/다음 버튼, 화면 캡처 클릭(다음), 아래 점 표시를 담당한다.
/// 창이 열릴 때마다 첫 페이지부터 보여준다.
/// </summary>
public sealed class HelpCarousel : MonoBehaviour
{
    [SerializeField] private GameObject[] pages;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private TMP_Text nextLabel;
    [SerializeField] private TMP_Text pageLabel;
    [SerializeField] private Image[] dots;

    private int index;
    private bool bound;

    private void OnEnable()
    {
        Bind();
        Show(0);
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

        // 화면 캡처를 눌러도 다음 설명으로 넘어간다.
        if (pages == null) return;
        foreach (GameObject page in pages)
        {
            if (page == null) continue;
            Transform shot = page.transform.Find("Screenshot");
            Button shotButton = shot != null ? shot.GetComponent<Button>() : null;
            if (shotButton != null) shotButton.onClick.AddListener(Next);
        }
    }

    public void Next()
    {
        if (pages == null || pages.Length == 0) return;
        Show(index + 1 >= pages.Length ? 0 : index + 1);
    }

    public void Previous()
    {
        if (pages == null || pages.Length == 0) return;
        Show(Mathf.Max(0, index - 1));
    }

    private void Show(int newIndex)
    {
        if (pages == null || pages.Length == 0) return;
        index = Mathf.Clamp(newIndex, 0, pages.Length - 1);

        for (int i = 0; i < pages.Length; i++)
            if (pages[i] != null) pages[i].SetActive(i == index);

        bool last = index == pages.Length - 1;
        if (previousButton != null) previousButton.interactable = index > 0;
        if (nextLabel != null) nextLabel.text = last ? "처음으로" : "다음  ›";
        if (pageLabel != null) pageLabel.text = $"{index + 1} / {pages.Length}";

        if (dots == null) return;
        for (int i = 0; i < dots.Length; i++)
        {
            if (dots[i] == null) continue;
            dots[i].color = i == index ? (Color)WizardSkin.Blue : WizardSkin.Line;
            dots[i].rectTransform.sizeDelta = new Vector2(i == index ? 26f : 10f, 10f);
        }
    }
}
