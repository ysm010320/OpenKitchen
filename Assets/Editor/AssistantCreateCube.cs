using UnityEngine;
using UnityEditor;

[InitializeOnLoad]
public class AssistantCreateCube
{
    static AssistantCreateCube()
    {
        // SessionState를 사용하여 Unity 에디터가 켜져있는 동안 한 번만 실행되도록 합니다.
        if (!SessionState.GetBool("AssistantCubeCreated", false))
        {
            EditorApplication.delayCall += () => 
            {
                // 큐브 생성
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "AssistantCube";
                cube.transform.position = Vector3.zero;
                
                // 생성 완료 상태 저장
                SessionState.SetBool("AssistantCubeCreated", true);
                Debug.Log("AI 어시스턴트가 씬에 큐브를 생성했습니다!");
            };
        }
    }
}
