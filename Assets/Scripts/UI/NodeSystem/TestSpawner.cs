using UnityEngine;
using UnityEngine.UI;
using NodeSystem;

public class TestSpawner : MonoBehaviour
{
    public NodeWorkspaceManager manager;
    public string targetBlockType = "SpawnGuest";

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
            Debug.Log("✅ TestSpawner 연결 완료");
        }
    }

    /// <summary>
    /// 버튼 클릭 시 블록 생성
    /// </summary>
    public void SpawnRandomNode()
    {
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