using System.Text;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Bien scene VrMain thanh chuyen tham quan: DENMAU (khuon vien) va den_chinh_den_mau (noi that den chinh, dat tach rieng).
// Cua den chinh trong khuon vien co bien "Enter Main Temple", trong noi that co bien "Back to Temple Grounds":
// ngam tia teleport vao bien de qua khu kia. Cho dat bien co 1 be thuong.
// Chay lai an toan: pad va cong dich chuyen duoc dung lai, TimeOfDay va VrMenu da co thi giu nguyen (khong mat mau da chinh)
public static class TempleTourSetupMenu
{
    public const string TEMPLE_PADS_GROUP = "MainTemple";
    public const string GROUNDS_PADS_GROUP = "TempleGrounds";

    private const string MENU_SETUP = "Tools/DenMau/Setup Temple Tour";
    private const string MENU_REBUILD_PORTALS = "Tools/DenMau/Rebuild Temple Portals";
    private const string DIALOG_TITLE = "Setup Temple Tour";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[TempleTourSetup]";
    private const string UNDO_NAME = "Setup Temple Tour";

    private const string GROUNDS_NAME = "DENMAU";
    private const string TEMPLE_NAME = "den_chinh_den_mau";
    private const string PAD_PREFAB_PATH = "Assets/_Denmau/Prefabs/PF_TeleportPad.prefab";
    private const string SIGN_MATERIAL_PATH = "Assets/_Denmau/Materials/M_PortalSignText.mat";
    private const string SKY_MATERIAL_PATH = "Assets/_Denmau/Materials/M_SkyProcedural.mat";

    public const string PORTALS_ROOT_NAME = "TemplePortals";
    public const string GROUNDS_PORTAL_NAME = "Portal_EnterMainTemple";
    public const string TEMPLE_PORTAL_NAME = "Portal_BackToGrounds";
    public const string TEMPLE_ENDPOINT_NAME = "Endpoint_MainTemple";
    public const string GROUNDS_ENDPOINT_NAME = "Endpoint_TempleGrounds";
    private const string TIME_OF_DAY_NAME = "TimeOfDay";
    // Chu tieng Viet do nguoi dung tu dat tren bien (18/12/2026): giu khi dung lai cong
    private const string LABEL_ENTER_TEMPLE = "Lối vào điện chính";
    private const string LABEL_BACK_TO_GROUNDS = "Quay trở lại ngoài sân";
    private const string GROUNDS_SPOT_PAD_NAME = "TP_EnterTempleSpot";
    private const string TEMPLE_SPOT_PAD_NAME = "TP_ExitTempleSpot";
    private const float LABEL_HEIGHT = 1.5f;
    private const float LABEL_FONT_SIZE = 1.6f;
    // Don vi cua shader TMP (0..1 theo do day net SDF)
    private const float SIGN_OUTLINE_WIDTH = 0.25f;
    private const float SIGN_FACE_DILATE = 0.1f;
    private const float GROUND_PROBE_HEIGHT = 1.2f;
    private const float GROUND_PROBE_LENGTH = 3f;

    // Mat tien den trong khuon vien xoay lech khoang 12 do so voi truc Z
    private const float GROUNDS_FACING_HALL = 192f;
    private const float GROUNDS_FACING_GATE = 12f;
    private const float TEMPLE_FACING_ALTAR = 180f;
    // Chu quay ve phia nguoi dung giua den
    private const float TEMPLE_PORTAL_YAW = 45f;

    private static readonly Color SIGN_OUTLINE_COLOR = new Color(0.02f, 0.03f, 0.02f, 1f);

    // Toa do tinh theo goc cua tung model -> doi cho model roi chay lai menu van dung
    private static readonly Vector3 START_LOCAL = new Vector3(-21.4f, 0f, -40f);
    private static readonly Vector3 GROUNDS_PORTAL_LOCAL = new Vector3(-21.3f, 0f, -72.8f);
    private static readonly Vector3 GROUNDS_ENDPOINT_LOCAL = new Vector3(-21.8f, 0f, -70.4f);
    private static readonly Vector3 TEMPLE_ENDPOINT_LOCAL = new Vector3(0f, 0f, -1.3f);
    private static readonly Vector3 TEMPLE_PORTAL_LOCAL = new Vector3(2.1f, 0f, -1.3f);

    // Test_3D cung tat cac cach di chuyen nay: chi di bang teleport pad, khong xoay / troi man hinh nen do chong mat
    private static readonly string[] DISABLED_LOCOMOTION =
    {
        "Locomotion/Turn",
        "Locomotion/Move",
        "Locomotion/Grab Move",
        "Locomotion/Climb",
        "Locomotion/Gravity",
        "Locomotion/Jump",
    };

    // Do thu dat san luc tao scene VrMain; san thu de len san den nen phai bo
    private static readonly string[] TEST_OBJECTS = { "Teleport Floor", "Grab Test Cube" };

    [MenuItem(MENU_SETUP)]
    private static void SetupFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Stop Play Mode first.", DIALOG_OK);
            return;
        }

        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{Setup(SceneManager.GetActiveScene())}\nPress Ctrl+S to save the scene.", DIALOG_OK);
    }

    // Rieng 2 cong (bien + be thuong o cho dat bien): cac teleport pad khac da chinh tay khong bi dung toi
    [MenuItem(MENU_REBUILD_PORTALS)]
    private static void RebuildPortalsFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Stop Play Mode first.", DIALOG_OK);
            return;
        }

        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{RebuildPortals(SceneManager.GetActiveScene())}\nPress Ctrl+S to save the scene.", DIALOG_OK);
    }

    public static string RebuildPortals(Scene scene)
    {
        GameObject grounds = FindRoot(scene, GROUNDS_NAME);
        GameObject temple = FindRoot(scene, TEMPLE_NAME);
        GameObject padPrefab = LoadPadPrefab();
        if (grounds == null || temple == null || padPrefab == null)
        {
            return $"Nothing changed. Open the VrMain scene first. Needed: '{GROUNDS_NAME}', '{TEMPLE_NAME}' and {PAD_PREFAB_PATH}.";
        }

        Undo.SetCurrentGroupName(UNDO_NAME);
        int undoGroup = Undo.GetCurrentGroup();
        StringBuilder report = new StringBuilder();
        BuildPortals(scene, grounds.transform, temple.transform);
        report.AppendLine($"Both portal signs were rebuilt; {BuildPortalSpotPads(scene, padPrefab, grounds.transform, temple.transform)} normal pad(s) placed under them. Other pads were not touched.");
        AppendPadMenus(scene, report);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        report.Append("Run Apply Quest Optimizations, then Build Minimap, then Setup Visitor Guide.");
        return report.ToString();
    }

    public static string Setup(Scene scene)
    {
        GameObject grounds = FindRoot(scene, GROUNDS_NAME);
        GameObject temple = FindRoot(scene, TEMPLE_NAME);
        XROrigin rig = FindInScene<XROrigin>(scene);
        Light sun = FindSun(scene);
        GameObject padPrefab = LoadPadPrefab();
        if (grounds == null || temple == null || rig == null || rig.Camera == null || sun == null || padPrefab == null)
        {
            return $"Nothing changed. Open the VrMain scene first. Needed: '{GROUNDS_NAME}', '{TEMPLE_NAME}', an XR Origin, a Directional Light and {PAD_PREFAB_PATH}.";
        }

        Undo.SetCurrentGroupName(UNDO_NAME);
        int undoGroup = Undo.GetCurrentGroup();
        StringBuilder report = new StringBuilder();
        RemoveTestObjects(scene);
        report.AppendLine($"{GROUNDS_NAME}: {TempleColliderBuilder.Build(grounds)}.");
        report.AppendLine($"{TEMPLE_NAME}: {TempleColliderBuilder.Build(temple)}.");
        Physics.SyncTransforms();

        BuildPortals(scene, grounds.transform, temple.transform);
        report.AppendLine($"Temple grounds: {TeleportAnchorGenerator.Generate(CreateGroundsSettings(grounds), padPrefab)} teleport pads.");
        report.AppendLine($"Main temple: {TeleportAnchorGenerator.Generate(CreateTempleSettings(temple), padPrefab)} teleport pads.");
        report.AppendLine($"Portal signs: {BuildPortalSpotPads(scene, padPrefab, grounds.transform, temple.transform)} normal pad(s) placed under them.");
        AppendPadMenus(scene, report);
        SetupRig(rig, ToGround(grounds.transform, START_LOCAL));
        report.AppendLine($"Time of day: {SetupTimeOfDay(scene, sun, rig.Camera)}");

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"{LOG_PREFIX} {report}");
        return report.ToString();
    }

    public static GameObject LoadPadPrefab()
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(PAD_PREFAB_PATH);
    }

    // Be moi o cho bien phai vao danh sach an khi khong ngam / an khi dung len
    private static void AppendPadMenus(Scene scene, StringBuilder report)
    {
        report.AppendLine(StandingPadHiderMenu.Setup(scene));
        report.AppendLine(TeleportPadVisibilityMenu.Setup(scene));
    }

    public static TeleportAnchorSettings CreateGroundsSettings(GameObject grounds)
    {
        TeleportAnchorSettings settings = new TeleportAnchorSettings
        {
            mapRoot = grounds,
            groupName = GROUNDS_PADS_GROUP,
            startPoint = ToGround(grounds.transform, START_LOCAL),
            maxTeleportDistance = 6f,
        };
        settings.keepClear.Add(ToGround(grounds.transform, GROUNDS_PORTAL_LOCAL));
        return settings;
    }

    // Trong den chat: pad day hon, than nguoi hep hon de vao duoc loi di giua cac ban tho
    public static TeleportAnchorSettings CreateTempleSettings(GameObject temple)
    {
        TeleportAnchorSettings settings = new TeleportAnchorSettings
        {
            mapRoot = temple,
            groupName = TEMPLE_PADS_GROUP,
            startPoint = ToGround(temple.transform, TEMPLE_ENDPOINT_LOCAL),
            maxTeleportDistance = 2.4f,
            maxStandHeight = 0.2f,
            playerRadius = 0.25f,
            requireRoof = true,
            keepClearRadius = 1f,
        };
        settings.keepClear.Add(ToGround(temple.transform, TEMPLE_PORTAL_LOCAL));
        return settings;
    }

    public static GameObject FindGrounds(Scene scene)
    {
        return FindRoot(scene, GROUNDS_NAME);
    }

    public static GameObject FindTemple(Scene scene)
    {
        return FindRoot(scene, TEMPLE_NAME);
    }

    // Cong = bien chi dan dang nut: tro tia tay cam vao bien roi bop co thi qua khu kia (khong con la diem teleport).
    // Bien khong co nen (nguoi dung yeu cau), chu co vien toi de doc duoc tren tuong trang
    private static void BuildPortals(Scene scene, Transform grounds, Transform temple)
    {
        GameObject oldRoot = FindRoot(scene, PORTALS_ROOT_NAME);
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot);
        }

        GameObject root = new GameObject(PORTALS_ROOT_NAME);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        TeleportationProvider provider = FindInScene<TeleportationProvider>(scene);
        XROrigin rig = FindInScene<XROrigin>(scene);
        Camera eventCamera = rig != null ? rig.Camera : null;

        Transform templeEndpoint = CreateEndpoint(root.transform, TEMPLE_ENDPOINT_NAME, ToGround(temple, TEMPLE_ENDPOINT_LOCAL), TEMPLE_FACING_ALTAR);
        Transform groundsEndpoint = CreateEndpoint(root.transform, GROUNDS_ENDPOINT_NAME, ToGround(grounds, GROUNDS_ENDPOINT_LOCAL), GROUNDS_FACING_GATE);
        PortalSignBuilder.Create(root.transform, GROUNDS_PORTAL_NAME, LABEL_ENTER_TEMPLE, LABEL_FONT_SIZE,
            ToGround(grounds, GROUNDS_PORTAL_LOCAL) + Vector3.up * LABEL_HEIGHT, Quaternion.Euler(0f, GROUNDS_FACING_HALL, 0f),
            templeEndpoint, provider, eventCamera);
        PortalSignBuilder.Create(root.transform, TEMPLE_PORTAL_NAME, LABEL_BACK_TO_GROUNDS, LABEL_FONT_SIZE,
            ToGround(temple, TEMPLE_PORTAL_LOCAL) + Vector3.up * LABEL_HEIGHT, Quaternion.Euler(0f, TEMPLE_PORTAL_YAW, 0f),
            groundsEndpoint, provider, eventCamera);
    }

    // Cho dung duoi bien tung la be cong: gio la be thuong, nam trong nhom pad cua khu de an / hien cung cac be khac.
    // Phai goi sau Teleport Anchor Generator (no xoa ca nhom). Tra ve so be dat duoc
    private static int BuildPortalSpotPads(Scene scene, GameObject padPrefab, Transform grounds, Transform temple)
    {
        int count = 0;
        count += ReplaceSpotPad(scene, padPrefab, GROUNDS_PADS_GROUP, GROUNDS_SPOT_PAD_NAME, ToGround(grounds, GROUNDS_PORTAL_LOCAL));
        count += ReplaceSpotPad(scene, padPrefab, TEMPLE_PADS_GROUP, TEMPLE_SPOT_PAD_NAME, ToGround(temple, TEMPLE_PORTAL_LOCAL));
        return count;
    }

    private static int ReplaceSpotPad(Scene scene, GameObject padPrefab, string groupName, string padName, Vector3 point)
    {
        Transform group = TeleportAnchorGenerator.FindGroup(scene, groupName);
        if (group == null)
        {
            return 0;
        }

        Transform oldPad = group.Find(padName);
        if (oldPad != null)
        {
            Undo.DestroyObjectImmediate(oldPad.gameObject);
        }

        TeleportAnchorGenerator.CreateAnchor(padPrefab, group, point, padName);
        return 1;
    }

    private static Transform CreateEndpoint(Transform parent, string endpointName, Vector3 position, float yaw)
    {
        GameObject endpoint = new GameObject(endpointName);
        endpoint.transform.SetParent(parent, false);
        endpoint.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        return endpoint.transform;
    }

    // Ban sao vat lieu cua font + vien toi: bo nen roi chu xanh van doc duoc tren tuong trang / nen troi
    public static Material LoadOrCreateSignMaterial(TMP_FontAsset font)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(SIGN_MATERIAL_PATH);
        if (material == null)
        {
            material = new Material(font.material);
            AssetDatabase.CreateAsset(material, SIGN_MATERIAL_PATH);
        }

        material.EnableKeyword(ShaderUtilities.Keyword_Outline);
        material.SetFloat(ShaderUtilities.ID_OutlineWidth, SIGN_OUTLINE_WIDTH);
        material.SetColor(ShaderUtilities.ID_OutlineColor, SIGN_OUTLINE_COLOR);
        material.SetFloat(ShaderUtilities.ID_FaceDilate, SIGN_FACE_DILATE);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void SetupRig(XROrigin rig, Vector3 startPosition)
    {
        Undo.RecordObject(rig.transform, UNDO_NAME);
        rig.transform.SetPositionAndRotation(startPosition, Quaternion.Euler(0f, GROUNDS_FACING_HALL, 0f));
        Undo.RecordObject(rig, UNDO_NAME);
        // Floor: cao do mat lay theo nguoi that, khong cong them do cao mac dinh cua rig
        rig.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
        foreach (string path in DISABLED_LOCOMOTION)
        {
            Transform locomotion = rig.transform.Find(path);
            if (locomotion != null)
            {
                Undo.RecordObject(locomotion.gameObject, UNDO_NAME);
                locomotion.gameObject.SetActive(false);
            }
        }
    }

    private static string SetupTimeOfDay(Scene scene, Light sun, Camera head)
    {
        Material sky = AssetDatabase.LoadAssetAtPath<Material>(SKY_MATERIAL_PATH);
        if (sky == null)
        {
            return $"sky material not found at {SKY_MATERIAL_PATH}.";
        }

        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        Undo.RecordObject(sun, UNDO_NAME);
        sun.lightmapBakeType = LightmapBakeType.Realtime;

        TimeOfDayController controller = FindInScene<TimeOfDayController>(scene);
        if (controller == null)
        {
            GameObject controllerObject = new GameObject(TIME_OF_DAY_NAME);
            Undo.RegisterCreatedObjectUndo(controllerObject, UNDO_NAME);
            controller = controllerObject.AddComponent<TimeOfDayController>();
            VrMenuBuilder.AssignReference(controller, "sun", sun);
        }

        if (FindInScene<VrMenuPanel>(scene) != null)
        {
            return "ready, existing VR menu kept.";
        }

        return $"ready, VR menu {VrMenuBuilder.Build(controller, head)}";
    }

    private static void RemoveTestObjects(Scene scene)
    {
        foreach (string testObject in TEST_OBJECTS)
        {
            GameObject found = FindRoot(scene, testObject);
            if (found != null)
            {
                Undo.DestroyObjectImmediate(found);
            }
        }
    }

    // Chi tinh san cua model: teleport pad cu con nam do cung co collider, do trung no thi diem den bi nang len
    private static Vector3 ToGround(Transform model, Vector3 localPosition)
    {
        Vector3 position = model.TransformPoint(localPosition);
        RaycastHit[] hits = Physics.RaycastAll(position + Vector3.up * GROUND_PROBE_HEIGHT, Vector3.down, GROUND_PROBE_LENGTH,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        foreach (RaycastHit hit in hits)
        {
            if (hit.distance < nearest && hit.transform.IsChildOf(model))
            {
                nearest = hit.distance;
                position = hit.point;
            }
        }

        return position;
    }

    private static Light FindSun(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Light light in root.GetComponentsInChildren<Light>())
            {
                if (light.type == LightType.Directional)
                {
                    return light;
                }
            }
        }

        return null;
    }

    public static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    public static GameObject FindRoot(Scene scene, string rootName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == rootName)
            {
                return root;
            }
        }

        return null;
    }
}
