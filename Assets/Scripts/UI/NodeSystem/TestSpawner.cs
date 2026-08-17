using UnityEngine;
using UnityEngine.UI;
using NodeSystem;
using UnityEngine.EventSystems;
using TMPro;

public class TestSpawner : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
{
    public NodeWorkspaceManager manager;
    public string targetBlockType = "SpawnGuest";
    private int lastSpawnFrame = -1;

    private void Start()
    {
        // 매니저가 없으면 자동으로 찾기
        if (manager == null)
        {
            manager = FindObjectOfType<NodeWorkspaceManager>();
        }

        Button btn = GetComponent<Button>();

        if (btn != null)
        {
            btn.interactable = true;
            btn.onClick.RemoveListener(SpawnRandomNode);
            btn.onClick.AddListener(SpawnRandomNode);
        }

        // TMP 글자는 표시만 하고 터치 판정은 부모 Button이 받습니다.
        foreach (TMP_Text tmpText in GetComponentsInChildren<TMP_Text>(true))
        {
            tmpText.raycastTarget = false;
        }

        Debug.Log($"[UI 터치 테스트] {targetBlockType} 버튼 준비 완료");
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        Debug.Log(
            $"[UI 터치 테스트] DOWN | {targetBlockType} | " +
            $"장치={eventData.pointerId} | 위치={eventData.position}"
        );
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        Debug.Log(
            $"[UI 터치 테스트] CLICK | {targetBlockType} | " +
            $"위치={eventData.position}"
        );
        SpawnRandomNode();
    }

    /// <summary>
    /// 버튼 클릭 시 블록 생성
    /// </summary>
    public void SpawnRandomNode()
    {
        // Button.onClick과 IPointerClick이 함께 들어와도 블록은 한 번만 생성합니다.
        if (lastSpawnFrame == Time.frameCount)
        {
            return;
        }
        lastSpawnFrame = Time.frameCount;

        Debug.Log($"🟢 {targetBlockType} 버튼 클릭");

        if (manager == null)
        {
            Debug.LogError("❌ NodeWorkspaceManager를 찾을 수 없습니다.");
            return;
        }

        Vector2 randomPos = new Vector2(
            Random.Range(-50f, 50f),
            Random.Range(-50f, 50f)
        );

        // ★ 블록 타입을 함께 전달
        BlockNode node =
            manager.CreateNode(
                randomPos,
                targetBlockType
            );

        if (node == null)
        {
            Debug.LogError("❌ 블록 생성 실패");
            return;
        }

        Debug.Log(
            $"✅ {targetBlockType} 블록 생성 완료\n" +
            $"위치 : {randomPos}"
        );
    }
}
