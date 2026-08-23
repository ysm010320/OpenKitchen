#if UNITY_EDITOR
using Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RestaurantFloorColliderMenu
{
    [MenuItem("Tools/Simulation/식당 바닥 콜라이더 추가")]
    public static void AddFloorCollidersInScene()
    {
        RestaurantFloorColliderBuilder.ResetCache();
        int added = RestaurantFloorColliderBuilder.EnsureRestaurantFloorColliders();
        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene()
        );
        Debug.Log($"[RestaurantFloor] 씬에 바닥 콜라이더 {added}개 추가 완료");
    }
}
#endif
