using System.Collections.Generic;
using Oculus.Interaction.DistanceReticles;
using Oculus.Interaction.Input;
using Oculus.Interaction.Locomotion;
using Oculus.Interaction.Surfaces;
using Simulation;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Meta Interaction SDK 의 이동 입력을 우리 이동 코드(PlayerLocomotion)로 넘깁니다.
/// - 회전(끊어서/부드럽게)과 컨트롤러 이동 방식(스틱/텔레포트)은 설정 창 값(VrLocomotionPrefs)대로 리그에 적용합니다.
/// - 입력과 표시는 Meta 것을 그대로 씁니다: 컨트롤러 스틱 이동·회전, 텔레포트 포물선과 착지 표시, 맨손 제스처
///   (엄지로 검지 옆면: 가운데 탭 = 텔레포트 포물선 켜기, 앞·뒤로 쓸기 = 한 걸음, 좌우로 쓸기 = 회전).
/// - 몸을 실제로 움직이는 건 PlayerLocomotion 하나입니다. 바닥 높이 맞춤, 손님 밀어내기, 끼임 탈출, PC 키보드 이동을
///   그쪽이 이미 맡고 있어서, Meta 이동 본체(FirstPersonLocomotor)를 켜면 둘이 서로 리그를 옮기며 부딪칩니다.
///   스틱 이동의 가속·감속 계산은 FirstPersonLocomotor 와 같은 공식을 PlayerLocomotion 에 옮겨 두었습니다.
/// - 텔레포트 대상: 1층 바닥 타일만 TeleportFloor 레이어로 옮겨 착지할 수 있는 면으로 쓰고,
///   그 밖의 모든 충돌체(벽, 문, 테이블, 손님, 바깥 땅 등)는 포물선을 막는 면으로 씁니다(Meta PhysicsLayerSurface).
/// - 헤드셋이 켜져 있을 때만 동작합니다. PC 화면에서는 PlayerLocomotion 의 키보드 이동만 씁니다.
/// </summary>
public sealed class IsdkLocomotionBridge : MonoBehaviour
{
    /// <summary>텔레포트로 착지할 수 있는 바닥의 물리 레이어 이름(Project Settings > Tags and Layers 6번).</summary>
    public const string TeleportFloorLayerName = "TeleportFloor";

    // 1층 바닥 타일만 착지할 수 있게 합니다(위층·바깥 타일 제외).
    private const float FirstFloorMaxTopY = 1f;

    private readonly List<LocomotionEventsConnection> outputs = new List<LocomotionEventsConnection>();
    private readonly List<GameObject> teleportTargets = new List<GameObject>();
    private PlayerLocomotion locomotion;
    private Transform rigRoot;
    private bool headsetActive;

    /// <summary>
    /// 씬에 Meta 상호작용 리그가 있으면 PlayerLocomotion 옆에 붙여 Meta 이동 입력을 넘기기 시작합니다.
    /// 리그가 없는 씬에서는 아무것도 하지 않습니다.
    /// </summary>
    public static IsdkLocomotionBridge AttachTo(PlayerLocomotion locomotion)
    {
        if (locomotion == null) return null;

        IsdkLocomotionBridge existing = locomotion.GetComponent<IsdkLocomotionBridge>();
        if (existing != null) return existing;

        OVRCameraRigRef rig = FindFirstObjectByType<OVRCameraRigRef>(FindObjectsInactive.Exclude);
        if (rig == null) return null;

        IsdkLocomotionBridge bridge = locomotion.gameObject.AddComponent<IsdkLocomotionBridge>();
        bridge.Initialize(locomotion, rig);
        return bridge;
    }

    private void Initialize(PlayerLocomotion target, OVRCameraRigRef rig)
    {
        locomotion = target;

        // 손별 LocomotionOutput 이 그 손의 모든 이동 신호(컨트롤러·맨손)를 모아 내보냅니다.
        // 그 뒤의 Meta 이동 본체(Locomotor)는 꺼 두었으므로 여기서 받아 PlayerLocomotion 으로 넘깁니다.
        foreach (LocomotionEventsConnection connection in rig.GetComponentsInChildren<LocomotionEventsConnection>(true))
        {
            if (connection.name != "LocomotionOutput") continue;
            connection.WhenLocomotionPerformed += HandleLocomotionEvent;
            outputs.Add(connection);
        }

        rigRoot = rig.transform;
        ApplyLocomotionPrefs();
        VrLocomotionPrefs.Changed += ApplyLocomotionPrefs;

        SetupTeleportTargets();
    }

    /// <summary>
    /// 설정 창의 회전·이동 방식(VrLocomotionPrefs)을 Meta 리그에 적용합니다(2026-11-28).
    /// Meta 이동 설정 묶음(LocomotionSettings)은 꺼 둔 Locomotor 아래에 있어 적용되지 않으므로, 그 묶음이 하던 일을
    /// 여기서 똑같이 합니다: 회전은 TurnerEventBroadcaster.TurnMethod 를 바꾸고(TurningSetting 과 같음),
    /// 이동 방식은 컨트롤러 이동 오브젝트를 켜고 끕니다(MovingSetting 에 씬에 저장된 목록과 같음).
    /// </summary>
    private void ApplyLocomotionPrefs()
    {
        if (rigRoot == null) return;

        TurnerEventBroadcaster.TurnMode turnMode = VrLocomotionPrefs.SmoothTurn
            ? TurnerEventBroadcaster.TurnMode.Smooth
            : TurnerEventBroadcaster.TurnMode.Snap;
        foreach (TurnerEventBroadcaster turner in rigRoot.GetComponentsInChildren<TurnerEventBroadcaster>(true))
        {
            turner.TurnMethod = turnMode;
        }
        if (locomotion != null)
        {
            locomotion.turnMode = VrLocomotionPrefs.SmoothTurn ? PlayerLocomotion.TurnMode.Smooth : PlayerLocomotion.TurnMode.Snap;
        }

        // 텔레포트: 양손 모두 텔레포트·회전·한 걸음. 스틱: 왼손 미끄러지기, 오른손 회전, 양손 스틱 동작.
        bool teleport = VrLocomotionPrefs.TeleportMove;
        foreach (Transform group in rigRoot.GetComponentsInChildren<Transform>(true))
        {
            if (group.name != "LocomotionControllerInteractorGroup") continue;

            bool left = IsUnder(group, "ComprehensiveInteractorsLeft");
            SetChildActive(group, "TeleportControllerInteractor", teleport);
            SetChildActive(group, "ControllerStepInteractor", teleport);
            SetChildActive(group, "ControllerTurnerInteractor", teleport || !left);
            SetChildActive(group, "ControllerSlideInteractor", !teleport && left);
            SetChildActive(group, "ControllerLocomotionSlideActions", !teleport);
        }
    }

    private static bool IsUnder(Transform child, string ancestorName)
    {
        for (Transform t = child.parent; t != null; t = t.parent)
        {
            if (t.name == ancestorName) return true;
        }
        return false;
    }

    private static void SetChildActive(Transform parent, string childName, bool active)
    {
        Transform child = parent.Find(childName);
        if (child != null && child.gameObject.activeSelf != active) child.gameObject.SetActive(active);
    }

    private void Update()
    {
        bool active = XRSettings.isDeviceActive;
        if (active == headsetActive) return;

        headsetActive = active;
        if (locomotion != null) locomotion.SetExternalInputActive(active);
    }

    private void OnDestroy()
    {
        VrLocomotionPrefs.Changed -= ApplyLocomotionPrefs;

        foreach (LocomotionEventsConnection connection in outputs)
        {
            if (connection != null) connection.WhenLocomotionPerformed -= HandleLocomotionEvent;
        }

        foreach (GameObject target in teleportTargets)
        {
            if (target != null) Destroy(target);
        }
    }

    private void HandleLocomotionEvent(LocomotionEvent locomotionEvent)
    {
        if (!headsetActive || locomotion == null) return;

        Pose pose = locomotionEvent.Pose;

        switch (locomotionEvent.Translation)
        {
            case LocomotionEvent.TranslationType.Velocity:
                locomotion.AddExternalVelocityInput(pose.position);
                break;
            case LocomotionEvent.TranslationType.Absolute:
            case LocomotionEvent.TranslationType.AbsoluteEyeLevel:
                locomotion.TryTeleportFeetTo(pose.position);
                break;
            case LocomotionEvent.TranslationType.Relative:
                locomotion.MoveRelative(pose.position);
                break;
        }

        switch (locomotionEvent.Rotation)
        {
            case LocomotionEvent.RotationType.Relative:
                locomotion.RotateYaw(SignedYaw(pose.rotation));
                break;
            case LocomotionEvent.RotationType.Velocity:
                // 초당 회전량이 들어옵니다(부드러운 회전).
                locomotion.RotateYaw(SignedYaw(pose.rotation) * Time.deltaTime);
                break;
            case LocomotionEvent.RotationType.Absolute:
                Transform head = Camera.main != null ? Camera.main.transform : null;
                if (head != null)
                {
                    locomotion.RotateYaw(Mathf.DeltaAngle(head.eulerAngles.y, pose.rotation.eulerAngles.y));
                }
                break;
        }
    }

    private static float SignedYaw(Quaternion rotation)
    {
        return Mathf.DeltaAngle(0f, rotation.eulerAngles.y);
    }

    // ───────────── 텔레포트 대상 ─────────────

    private void SetupTeleportTargets()
    {
        int floorLayer = LayerMask.NameToLayer(TeleportFloorLayerName);
        if (floorLayer < 0)
        {
            Debug.LogWarning($"[Teleport] '{TeleportFloorLayerName}' 레이어가 없어 텔레포트 바닥을 만들지 않았습니다.");
            return;
        }

        int floorTiles = AssignFirstFloorTiles(floorLayer);
        if (floorTiles == 0)
        {
            Debug.LogWarning("[Teleport] 1층 바닥 타일을 찾지 못해 텔레포트 바닥을 만들지 않았습니다.");
            return;
        }

        // 착지할 수 있는 바닥: TeleportFloor 레이어만
        CreateTeleportTarget("Teleport Floor", 1 << floorLayer, allowTeleport: true, tieBreakerScore: 1);

        // 포물선을 막는 면: 바닥과 UI 를 뺀 모든 충돌체(벽, 문 차단벽, 테이블, 손님, 바깥 땅 등)
        int uiLayer = LayerMask.NameToLayer("UI");
        int blockMask = ~(1 << floorLayer);
        if (uiLayer >= 0) blockMask &= ~(1 << uiLayer);
        CreateTeleportTarget("Teleport Blockers", blockMask, allowTeleport: false, tieBreakerScore: 0);

        Debug.Log($"[Teleport] 텔레포트 바닥 타일 {floorTiles}개 준비");
    }

    /// <summary>식당 1층 바닥 타일(SM_MCS_F, 바깥 타일 제외)의 충돌체를 TeleportFloor 레이어로 옮깁니다.</summary>
    private static int AssignFirstFloorTiles(int floorLayer)
    {
        GameObject restaurant = GameObject.Find("Resturant");
        if (restaurant == null) restaurant = GameObject.Find("Restaurant");
        if (restaurant == null) return 0;

        int count = 0;
        foreach (Collider collider in restaurant.GetComponentsInChildren<Collider>(true))
        {
            if (collider.isTrigger) continue;

            string objectName = collider.gameObject.name;
            if (!objectName.Contains("MCS_F") || objectName.Contains("OutSide")) continue;
            if (collider.bounds.max.y > FirstFloorMaxTopY) continue;

            collider.gameObject.layer = floorLayer;
            count++;
        }

        return count;
    }

    private void CreateTeleportTarget(string objectName, int layerMask, bool allowTeleport, int tieBreakerScore)
    {
        GameObject target = new GameObject(objectName);
        // 모든 컴포넌트를 연결한 뒤 켜야 SDK 컴포넌트의 Start 검사(필수 참조 확인)를 통과합니다.
        target.SetActive(false);

        PhysicsLayerSurface surface = target.AddComponent<PhysicsLayerSurface>();
        surface.LayerMask = layerMask;

        TeleportInteractable interactable = target.AddComponent<TeleportInteractable>();
        interactable.InjectAllTeleportInteractable(surface);
        interactable.AllowTeleport = allowTeleport;
        interactable.TieBreakerScore = tieBreakerScore;

        // 착지 표시(가능 = 기본 색, 불가 = 막힘 색)를 그리려면 이 데이터가 있어야 합니다.
        target.AddComponent<ReticleDataTeleport>();

        target.SetActive(true);
        teleportTargets.Add(target);
    }
}
