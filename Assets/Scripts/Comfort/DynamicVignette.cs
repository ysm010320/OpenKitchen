using UnityEngine;
using UnityEngine.XR;

namespace Simulation
{
    /// <summary>
    /// 동적 비네팅입니다. 플레이어가 컨트롤러로 이동하거나 회전(스냅 포함)하는 동안 시야 가장자리를
    /// 어둡게 덮어 VR 멀미를 줄이고, 멈추면 부드럽게 걷힙니다.
    ///
    /// - 사용자가 실제로 고개를 돌리거나 방 안에서 걷는 것은 반응하지 않습니다.
    ///   (플레이어 리그의 이동·회전, 즉 스틱으로 움직이는 경우만 계산합니다.)
    /// - 어두워질 때는 즉시, 걷힐 때는 releaseSeconds 에 걸쳐 서서히 움직입니다.
    ///   스냅 턴은 한 프레임에 크게 바뀌므로 짧게 깜빡이듯 어두워졌다 걷힙니다.
    /// - 비네팅이 보이지 않을 때는 그리지 않아 성능 부담이 없습니다.
    ///
    /// 시야각(FOV)은 헤드셋 렌즈로 고정되어 소프트웨어로 넓힐 수 없습니다. 데스크톱(헤드셋 없음) 미리보기
    /// 화면에서만 desktopFieldOfView 를 적용합니다.
    ///
    /// useVignette 를 끄면 아무것도 그리지 않습니다.
    /// </summary>
    public class DynamicVignette : MonoBehaviour
    {
        [Tooltip("끄면 비네팅을 쓰지 않습니다.")]
        public bool useVignette = true;

        [Tooltip("Hidden/Comfort/DynamicVignette 셰이더를 쓰는 머티리얼입니다. (Assets/Comfort/DynamicVignette.mat)")]
        public Material vignetteMaterial;

        [Header("세기")]
        [Tooltip("비네팅이 없을 때의 값입니다. (1.5 이상이면 화면에 보이지 않습니다)")]
        public float openAperture = 1.7f;
        [Tooltip("가장 강할 때의 값입니다. 작을수록 시야가 좁아집니다. 0.55 정도가 무난합니다.")]
        public float closedAperture = 0.55f;
        [Tooltip("가장자리가 부드럽게 번지는 정도입니다.")]
        public float feather = 0.35f;
        public Color color = Color.black;

        [Header("현실 보기")]
        [Tooltip("켜면 어두워지는 가장자리를 검은색 대신 패스스루(현실 영상)로 비웁니다. 기본은 꺼짐이라 가장자리는 검은색으로 덮이고 현실이 보이지 않습니다.")]
        public bool showPassthroughAtEdges = false;

        [Tooltip("패스스루 방식에서 가장 강할 때의 값입니다. 작을수록 현실이 보이는 가장자리 영역이 넓어집니다.")]
        public float passthroughClosedAperture = 0.45f;

        [Tooltip("패스스루 방식에서 가장자리가 번지는 정도입니다. 작을수록 현실이 선명하고 경계가 또렷하며, 클수록 흐릿하게 섞여 '약간만' 비칩니다.")]
        public float passthroughFeather = 0.08f;

        [Header("작동 조건")]
        [Tooltip("이 속도(m/s) 이상으로 이동하면 비네팅이 가장 강해집니다.")]
        public float linearSpeedForFull = 2.5f;
        [Tooltip("이 속도(m/s) 이하의 느린 이동은 무시합니다.")]
        public float linearDeadzone = 0.15f;
        [Tooltip("이 회전 속도(도/초) 이상이면 비네팅이 가장 강해집니다. 스냅 턴은 이 값을 크게 넘습니다.")]
        public float angularSpeedForFull = 100f;
        [Tooltip("이 회전 속도(도/초) 이하는 무시합니다.")]
        public float angularDeadzone = 8f;
        [Tooltip("움직임이 멈춘 뒤 비네팅이 완전히 걷히는 데 걸리는 시간(초)")]
        public float releaseSeconds = 0.35f;

        [Header("데스크톱 미리보기 전용")]
        [Tooltip("헤드셋이 없을 때만 카메라 시야각을 이 값으로 맞춥니다. 헤드셋 안에서는 적용되지 않습니다.")]
        public bool applyDesktopFov = true;
        public float desktopFieldOfView = 100f;

        [Header("Debug")]
        public bool verboseLogging;

        private Transform cameraTransform;
        private MeshRenderer quadRenderer;
        private Material materialInstance;
        private Transform lastRoot;
        private Vector3 previousPosition;
        private float previousYaw;
        private bool hasPrevious;
        private float aperture;
        private float nextCameraSearch;
        private float nextLog;
        private float nextModeCheck;
        private bool passthroughMode;
        private bool modeApplied;

        private void OnDestroy()
        {
            if (quadRenderer != null) Destroy(quadRenderer.gameObject);
            if (materialInstance != null) Destroy(materialInstance);
        }

        private void Update()
        {
            if (!useVignette || vignetteMaterial == null)
            {
                if (quadRenderer != null) quadRenderer.enabled = false;
                return;
            }

            EnsureSetup();
            if (cameraTransform == null || quadRenderer == null) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            if (Time.time >= nextModeCheck)
            {
                nextModeCheck = Time.time + 1f;
                ApplyBlendMode(showPassthroughAtEdges && IsPassthroughActive());
            }

            Transform root = cameraTransform.root;
            Vector3 position = root.position;
            float yaw = root.eulerAngles.y;

            // 처음 한 번이나 리그가 바뀐 경우, 프레임이 크게 끊긴 경우에는 기준만 다시 잡습니다.
            if (!hasPrevious || root != lastRoot || dt > 0.1f)
            {
                lastRoot = root;
                previousPosition = position;
                previousYaw = yaw;
                hasPrevious = true;
                return;
            }

            Vector3 delta = position - previousPosition;
            delta.y = 0f;
            float linearSpeed = delta.magnitude / dt;
            float angularSpeed = Mathf.Abs(Mathf.DeltaAngle(previousYaw, yaw)) / dt;
            previousPosition = position;
            previousYaw = yaw;

            float linearT = Mathf.InverseLerp(linearDeadzone, linearSpeedForFull, linearSpeed);
            float angularT = Mathf.InverseLerp(angularDeadzone, angularSpeedForFull, angularSpeed);
            float strength = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Max(linearT, angularT)));

            // 패스스루 방식은 가장자리를 또렷하게 비워야 현실이 선명하게 보입니다. (번지는 구간이 넓으면 흐릿하게만 비칩니다)
            float closed = passthroughMode ? passthroughClosedAperture : closedAperture;
            float edgeFeather = passthroughMode ? passthroughFeather : feather;
            float target = Mathf.Lerp(openAperture, closed, strength);

            // 어두워질 때는 즉시(스냅 턴 같은 한 프레임짜리 움직임도 놓치지 않게), 걷힐 때는 서서히.
            if (target < aperture)
            {
                aperture = target;
            }
            else
            {
                float release = (openAperture - closed) / Mathf.Max(0.05f, releaseSeconds);
                aperture = Mathf.MoveTowards(aperture, target, release * dt);
            }

            bool visible = aperture < openAperture - 0.02f;
            quadRenderer.enabled = visible;
            if (visible)
            {
                materialInstance.SetFloat("_Aperture", aperture);
                materialInstance.SetFloat("_Feather", edgeFeather);
                materialInstance.SetColor("_Color", color);
            }

            if (verboseLogging && visible && Time.time >= nextLog)
            {
                nextLog = Time.time + 0.5f;
                Debug.Log($"[Vignette] 이동 {linearSpeed:0.0}m/s 회전 {angularSpeed:0}°/s → 조리개 {aperture:0.00}");
            }
        }

        /// <summary>헤드셋에서 패스스루가 켜져 있는지 확인합니다.</summary>
        private static bool IsPassthroughActive()
        {
            return XRSettings.isDeviceActive &&
                   OVRManager.instance != null &&
                   OVRManager.instance.isInsightPassthroughEnabled;
        }

        /// <summary>
        /// 가장자리를 검은색으로 덮을지(기본), 투명하게 비워 패스스루가 보이게 할지 정합니다.
        /// 패스스루 모드는 화면의 알파 값이 그대로 전달되어야 해서 Premultiplied Alpha 모드를 켭니다.
        /// 패스스루가 실제로 나오지 않는 환경이라면 가장자리가 검은색으로 보이므로 기존과 같습니다.
        /// </summary>
        private void ApplyBlendMode(bool usePassthrough)
        {
            if (materialInstance == null) return;
            if (modeApplied && usePassthrough == passthroughMode) return;

            passthroughMode = usePassthrough;
            modeApplied = true;

            materialInstance.SetFloat("_PassthroughMode", usePassthrough ? 1f : 0f);
            materialInstance.SetFloat("_SrcBlend",
                (float)(usePassthrough ? UnityEngine.Rendering.BlendMode.Zero : UnityEngine.Rendering.BlendMode.SrcAlpha));
            materialInstance.SetFloat("_DstBlend",
                (float)(usePassthrough ? UnityEngine.Rendering.BlendMode.SrcAlpha : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));

            // 알파 채널: 검은색 모드에서는 알파가 1보다 낮아지지 않게(= 현실이 비치지 않게) 고정합니다.
            materialInstance.SetFloat("_SrcBlendA",
                (float)(usePassthrough ? UnityEngine.Rendering.BlendMode.Zero : UnityEngine.Rendering.BlendMode.One));
            materialInstance.SetFloat("_DstBlendA",
                (float)(usePassthrough ? UnityEngine.Rendering.BlendMode.SrcAlpha : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));

            if (usePassthrough)
            {
                try
                {
                    OVRManager.eyeFovPremultipliedAlphaModeEnabled = true;
                }
                catch (System.Exception exception)
                {
                    Debug.LogWarning("[Vignette] Premultiplied Alpha 모드를 켜지 못했습니다: " + exception.Message);
                }
            }

            Debug.Log("[Vignette] 가장자리 표시 방식: " + (usePassthrough ? "패스스루(현실)" : "검은색"));
        }

        private void EnsureSetup()
        {
            if (cameraTransform == null && Time.time >= nextCameraSearch)
            {
                nextCameraSearch = Time.time + 1f;
                Camera camera = Camera.main;
                if (camera != null)
                {
                    cameraTransform = camera.transform;

                    if (applyDesktopFov && !XRSettings.isDeviceActive)
                    {
                        camera.fieldOfView = desktopFieldOfView;
                    }
                }
            }

            if (cameraTransform == null) return;

            if (materialInstance == null)
            {
                materialInstance = new Material(vignetteMaterial) { name = "DynamicVignette (Instance)" };
                aperture = openAperture;
            }

            if (quadRenderer == null)
            {
                quadRenderer = CreateQuad(cameraTransform, materialInstance);
                quadRenderer.enabled = false;
            }
            else if (quadRenderer.transform.parent != cameraTransform)
            {
                quadRenderer.transform.SetParent(cameraTransform, false);
            }
        }

        /// <summary>
        /// 화면 전체를 덮는 사각형을 만듭니다. 셰이더가 uv 로 클립 공간을 직접 덮으므로
        /// 위치와 크기는 의미가 없고, 컬링되지 않도록 경계만 아주 크게 잡습니다.
        /// </summary>
        private static MeshRenderer CreateQuad(Transform parent, Material material)
        {
            Mesh mesh = new Mesh { name = "VignetteQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f),
                new Vector3(-1f, 1f, 0f), new Vector3(1f, 1f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 1f), new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);

            GameObject quad = new GameObject("DynamicVignetteQuad");
            quad.transform.SetParent(parent, false);
            quad.layer = parent.gameObject.layer;

            quad.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = quad.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return renderer;
        }
    }
}
