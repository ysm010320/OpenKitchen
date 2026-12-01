using UnityEngine;

/// <summary>
/// 퀘스트 단독 실행에서 포비티드 렌더링(시선 바깥쪽을 낮은 해상도로 그리기)을 켭니다(2026-11-30).
/// - GPU 부담을 줄여 프레임을 올리기 위한 설정입니다. 화면 가장자리만 거칠어지고 가운데는 그대로입니다.
/// - 동적 모드: GPU 가 여유 있을 땐 단계를 낮추고, 바쁠 때만 High 까지 올립니다.
/// - OpenXR 설정(Android)에서 "Meta XR Foveation" 기능이 켜져 있어야 적용됩니다.
/// - PC(Link·에디터)에서는 아무것도 하지 않습니다.
/// </summary>
public static class QuestFoveatedRendering
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Apply()
    {
        if (Application.platform != RuntimePlatform.Android) return;

        OVRManager.foveatedRenderingLevel = OVRManager.FoveatedRenderingLevel.High;
        OVRManager.useDynamicFoveatedRendering = true;
        Debug.Log($"[QuestFoveatedRendering] 포비티드 렌더링 켬: 단계={OVRManager.foveatedRenderingLevel}, 동적={OVRManager.useDynamicFoveatedRendering}");
    }
}
