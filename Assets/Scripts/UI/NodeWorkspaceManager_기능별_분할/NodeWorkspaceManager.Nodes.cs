using UnityEngine;

namespace NodeSystem
{
    /// <summary>
    /// NodeWorkspaceManager의 노드 생성 기능입니다.
    /// 블록 타입에 맞는 프리팹을 선택하고 작업 공간에 생성합니다.
    /// </summary>
    public partial class NodeWorkspaceManager
    {
        /// <summary>
        /// 기본 블록 프리팹을 사용하여 노드를 생성합니다.
        /// </summary>
        public BlockNode CreateNode(
            Vector2 localPosition
        )
        {
            return CreateNode(
                localPosition,
                string.Empty
            );
        }

        /// <summary>
        /// 블록 타입에 맞는 전용 프리팹을 선택하여 노드를 생성합니다.
        /// </summary>
        public BlockNode CreateNode(
            Vector2 localPosition,
            string blockType
        )
        {
            if (nodeLayer == null)
            {
                Debug.LogError(
                    "NodeWorkspaceManager: " +
                    "Node Layer가 연결되지 않았습니다."
                );
                return null;
            }

            GameObject prefabToSpawn =
                GetPrefabForBlockType(blockType);

            if (prefabToSpawn == null)
            {
                Debug.LogError(
                    "NodeWorkspaceManager: " +
                    $"'{blockType}' 타입에 사용할 " +
                    "프리팹이 없습니다."
                );
                return null;
            }

            GameObject nodeObject =
                Instantiate(
                    prefabToSpawn,
                    nodeLayer
                );

            RectTransform rectTransform =
                nodeObject.GetComponent<RectTransform>();

            if (rectTransform == null)
            {
                Debug.LogError(
                    $"{prefabToSpawn.name} 프리팹 루트에 " +
                    "RectTransform이 없습니다."
                );
                Destroy(nodeObject);
                return null;
            }

            rectTransform.anchoredPosition =
                localPosition;

            BlockNode node =
                nodeObject.GetComponent<BlockNode>();

            if (node == null)
            {
                Debug.LogError(
                    $"{prefabToSpawn.name} 프리팹 루트에 " +
                    "BlockNode 컴포넌트가 없습니다."
                );
                Destroy(nodeObject);
                return null;
            }

            node.blockId = nextBlockId;
            nextBlockId++;

            if (!string.IsNullOrEmpty(blockType))
            {
                node.SetBlockType(blockType);
            }

            Debug.Log(
                $"노드 생성 완료: " +
                $"ID={node.blockId}, " +
                $"Type={blockType}"
            );

            return node;
        }

        /// <summary>
        /// 블록 타입에 맞는 프리팹을 반환합니다.
        ///
        /// PopulationGuest와 FoodComplaint는 전용 UI가 필요하므로
        /// 각각의 전용 프리팹을 우선 사용합니다.
        /// </summary>
        private GameObject GetPrefabForBlockType(
            string blockType
        )
        {
            if (
                blockType == "PopulationGuest" ||
                blockType == "GuestArrival"
            )
            {
                if (
                    populationGuestBlockPrefab != null
                )
                {
                    return populationGuestBlockPrefab;
                }

                Debug.LogWarning(
                    "PopulationGuest 전용 프리팹이 " +
                    "연결되지 않아 기본 프리팹을 사용합니다."
                );

                return blockPrefab;
            }

            if (
                blockType == "FoodComplaint" ||
                blockType == "ComplaintRule"
            )
            {
                if (
                    foodComplaintBlockPrefab != null
                )
                {
                    return foodComplaintBlockPrefab;
                }

                Debug.LogWarning(
                    "FoodComplaint 전용 프리팹이 " +
                    "연결되지 않아 기본 프리팹을 사용합니다."
                );

                return blockPrefab;
            }

            return blockPrefab;
        }
    }
}
