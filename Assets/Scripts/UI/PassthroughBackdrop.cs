using UnityEngine;

/// <summary>
/// VR 패널 화면(위저드·메인메뉴) 뒤 배경을 패스스루(현실)로 바꿉니다(2026-11-29).
/// 시뮬레이션 주방과 같은 방식: 패스스루 층을 뒤(Underlay)에 깔고 카메라 배경을 투명하게 지워 현실이 드러나게 합니다.
/// 카메라 배경의 진하기(검정, 0~1)를 올리면 그만큼 현실을 가립니다(메인메뉴 인트로의 검은 화면 → 걷히며 현실).
/// Disable 하면 카메라 배경과 패스스루 설정을 원래대로 되돌립니다.
/// </summary>
public sealed class PassthroughBackdrop
{
    private OVRPassthroughLayer layer;
    private bool insightSaved;
    private bool savedInsight;
    private Camera camera;
    private CameraClearFlags savedClearFlags;
    private Color savedBackground;

    public bool Enabled => camera != null;

    public void Enable(Camera target, float darkness = 0f)
    {
        if (OVRManager.instance != null)
        {
            if (!insightSaved) savedInsight = OVRManager.instance.isInsightPassthroughEnabled;
            insightSaved = true;
            OVRManager.instance.isInsightPassthroughEnabled = true;
        }

        if (layer == null)
        {
            // 층 종류를 정한 뒤 켜야 처음부터 뒤(Underlay)에 깔립니다.
            GameObject layerObject = new GameObject("PassthroughBackdrop");
            layerObject.SetActive(false);
            layer = layerObject.AddComponent<OVRPassthroughLayer>();
            layer.overlayType = OVROverlay.OverlayType.Underlay;
            layerObject.SetActive(true);
        }
        layer.enabled = true;

        if (camera != target)
        {
            RestoreCamera();
            camera = target;
            if (camera != null)
            {
                savedClearFlags = camera.clearFlags;
                savedBackground = camera.backgroundColor;
            }
        }
        if (camera != null) camera.clearFlags = CameraClearFlags.SolidColor;
        SetDarkness(darkness);
    }

    /// <summary>현실을 가리는 검은 배경의 진하기(0 = 현실이 그대로, 1 = 완전히 검정).</summary>
    public void SetDarkness(float darkness)
    {
        if (camera == null) return;
        Color color = new Color(0f, 0f, 0f, Mathf.Clamp01(darkness));
        if (camera.backgroundColor != color) camera.backgroundColor = color;
    }

    public void Disable()
    {
        if (layer != null) layer.enabled = false;
        RestoreCamera();
        if (insightSaved && OVRManager.instance != null) OVRManager.instance.isInsightPassthroughEnabled = savedInsight;
    }

    public void Destroy()
    {
        Disable();
        if (layer != null) Object.Destroy(layer.gameObject);
        layer = null;
    }

    private void RestoreCamera()
    {
        if (camera == null) return;
        camera.clearFlags = savedClearFlags;
        camera.backgroundColor = savedBackground;
        camera = null;
    }
}
