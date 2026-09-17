using UnityEditor;
using UnityEngine;

public static class CopyGameObjectPathFromHierarchy
{
    [MenuItem("GameObject/Copy Path", false, 11)]
    static void CopyPath()
    {
        GameObject currentGameObject = Selection.activeGameObject;
        if (currentGameObject == null)
            return;

        string path = currentGameObject.name;
        while (currentGameObject.transform.parent != null)
        {
            currentGameObject = currentGameObject.transform.parent.gameObject;
            path = $"{currentGameObject.name}/{path}";
        }

        EditorGUIUtility.systemCopyBuffer = path;
    }

    [MenuItem("GameObject/Copy Path", true)]
    static bool CopyPathValidation() => Selection.gameObjects.Length == 1;
}