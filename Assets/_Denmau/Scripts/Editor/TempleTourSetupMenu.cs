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
// Cua den chinh trong khuon vien co cong dich chuyen vao noi that, trong noi that co cong quay ra.
// Chay lai an toan: pad va cong dich chuyen duoc dung lai, TimeOfDay va VrMenu da co thi giu nguyen (khong mat mau da chinh)
public static class TempleTourSetupMenu
{
    public const string TEMPLE_PADS_GROUP = "MainTemple";

    private const string MENU_SETUP = "Tools/DenMau/Setup Temple Tour";
    private const string MENU_REBUILD_PORTALS = "Tools/DenMau/Rebuild Temple Portals";
    private const string DIALOG_TITLE = "Setup Temple Tour";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[TempleTourSetup]";
    private const string UNDO_NAME = "Setup Temple Tour";

    private const string GROUNDS_NAME = "DENMAU";
    private const string TEMPLE_NAME = "den_chinh_den_mau";
    private const string PAD_PREFAB_PATH = "Assets/_Denmau/Prefabs/PF_TeleportPad.prefab";
    private const string PAD_MATERIAL_PATH = "Assets/_Denmau/Materials/M_TeleportPad.mat";
    private const string PORTAL_MATERIAL_PATH = "Assets/_Denmau/Materials/M_TeleportPortal.mat";
    private const string LABEL_BACK_MATERIAL_PATH = "Assets/_Denmau/Materials/M_PortalLabelBack.mat";
    private const string UNLIT_SHADER = "Universal Render Pipeline/Unlit";
    private const string SKY_MATERIAL_PATH = "Assets/_Denmau/Materials/M_SkyProcedural.mat";

    private const string PORTALS_ROOT_NAME = "TemplePortals";
    private const string TIME_OF_DAY_NAME = "TimeOfDay";
    private const string LABEL_ENTER_TEMPLE = "Enter Main Temple";
    private const string LABEL_BACK_TO_GROUNDS = "Back to Temple Grounds";
    private const string BASE_COLOR_PROPERTY = "_BaseColor";
    private const string COLOR_PROPERTY = "_Color";
    private const string SCRIPT_PROPERTY = "m_Script";
    private const float LABEL_HEIGHT = 1.5f;
    private const float LABEL_FONT_SIZE = 1.6f;
    private const float LABEL_BACK_OFFSET = 0.02f;
    private const float LABEL_PADDING = 0.15f;
    private const float GROUND_PROBE_HEIGHT = 1.2f;
    private const float GROUND_PROBE_LENGTH = 3f;
    private const float PORTAL_SURFACE_OFFSET = 0.01f;

    // Mat tien den trong khuon vien xoay lech khoang 12 do so voi truc Z
    private const float GROUNDS_FACING_HALL = 192f;
    private const float GROUNDS_FACING_GATE = 12f;
    private const float TEMPLE_FACING_ALTAR = 180f;
    // Chu quay ve phia nguoi dung giua den
    private const float TEMPLE_PORTAL_YAW = 45f;

    private static readonly Color PORTAL_COLOR = new Color(0.15f, 1f, 0.35f, 1f);
    private static readonly Color LABEL_BACK_COLOR = new Color(0.04f, 0.06f, 0.05f, 1f);
    private static readonly Vector2 LABEL_SIZE = new Vector2(3f, 0.4f);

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

    // Rieng 2 cong: khong dung toi teleport pad da chinh tay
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
        BuildPortals(scene, padPrefab, grounds.transform, temple.transform);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        return "Both temple portals were rebuilt. Teleport pads were not touched.";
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

        BuildPortals(scene, padPrefab, grounds.transform, temple.transform);
        report.AppendLine($"Temple grounds: {TeleportAnchorGenerator.Generate(CreateGroundsSettings(grounds), padPrefab)} teleport pads.");
        report.AppendLine($"Main temple: {TeleportAnchorGenerator.Generate(CreateTempleSettings(temple), padPrefab)} teleport pads.");
        report.AppendLine(StandingPadHiderMenu.Setup(scene));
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

    public static TeleportAnchorSettings CreateGroundsSettings(GameObject grounds)
    {
        TeleportAnchorSettings settings = new TeleportAnchorSettings
        {
            mapRoot = grounds,
            groupName = "TempleGrounds",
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

    private static void BuildPortals(Scene scene, GameObject padPrefab, Transform grounds, Transform temple)
    {
        GameObject oldRoot = FindRoot(scene, PORTALS_ROOT_NAME);
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot);
        }

        GameObject root = new GameObject(PORTALS_ROOT_NAME);
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        Material portalMaterial = LoadOrCreatePortalMaterial();

        Transform templeEndpoint = CreateEndpoint(root.transform, "Endpoint_MainTemple", ToGround(temple, TEMPLE_ENDPOINT_LOCAL), TEMPLE_FACING_ALTAR);
        Transform groundsEndpoint = CreateEndpoint(root.transform, "Endpoint_TempleGrounds", ToGround(grounds, GROUNDS_ENDPOINT_LOCAL), GROUNDS_FACING_GATE);
        CreatePortal(root.transform, padPrefab, portalMaterial, "Portal_EnterMainTemple", LABEL_ENTER_TEMPLE,
            ToGround(grounds, GROUNDS_PORTAL_LOCAL), GROUNDS_FACING_HALL, templeEndpoint);
        CreatePortal(root.transform, padPrefab, portalMaterial, "Portal_BackToGrounds", LABEL_BACK_TO_GROUNDS,
            ToGround(temple, TEMPLE_PORTAL_LOCAL), TEMPLE_PORTAL_YAW, groundsEndpoint);
    }

    private static Transform CreateEndpoint(Transform parent, string endpointName, Vector3 position, float yaw)
    {
        GameObject endpoint = new GameObject(endpointName);
        endpoint.transform.SetParent(parent, false);
        endpoint.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        return endpoint.transform;
    }

    private static void CreatePortal(Transform parent, GameObject padPrefab, Material material, string portalName, string label,
        Vector3 position, float yaw, Transform endpoint)
    {
        GameObject portal = (GameObject)PrefabUtility.InstantiatePrefab(padPrefab, parent);
        portal.name = portalName;
        portal.transform.SetPositionAndRotation(position + Vector3.up * PORTAL_SURFACE_OFFSET, Quaternion.Euler(0f, yaw, 0f));

        TemplePortalAnchor anchor = ReplaceWithPortalAnchor(portal);
        VrMenuBuilder.AssignReference(anchor, "destination", endpoint);
        anchor.matchOrientation = MatchOrientation.TargetUpAndForward;
        anchor.matchDirectionalInput = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(anchor);

        TeleportPadHighlight highlight = portal.GetComponentInChildren<TeleportPadHighlight>(true);
        VrMenuBuilder.AssignReference(highlight, "normalMaterial", material);
        Renderer padRenderer = (Renderer)new SerializedObject(highlight).FindProperty("padRenderer").objectReferenceValue;
        padRenderer.sharedMaterial = material;
        PrefabUtility.RecordPrefabInstancePropertyModifications(padRenderer);

        GameObject labelObject = new GameObject("Label");
        labelObject.transform.SetParent(portal.transform, false);
        labelObject.transform.localPosition = Vector3.up * LABEL_HEIGHT;
        TextMeshPro text = labelObject.AddComponent<TextMeshPro>();
        text.rectTransform.sizeDelta = LABEL_SIZE;
        text.text = label;
        text.fontSize = LABEL_FONT_SIZE;
        text.alignment = TextAlignmentOptions.Center;
        text.color = PORTAL_COLOR;
        CreateLabelBack(labelObject.transform, text.GetPreferredValues(label));
    }

    // Prefab be dung TeleportationAnchor thuong -> doi sang TemplePortalAnchor, giu nguyen thong so va moi cho dang tro toi no
    private static TemplePortalAnchor ReplaceWithPortalAnchor(GameObject portal)
    {
        TeleportationAnchor oldAnchor = portal.GetComponentInChildren<TeleportationAnchor>(true);
        TemplePortalAnchor newAnchor = oldAnchor.gameObject.AddComponent<TemplePortalAnchor>();
        SerializedObject target = new SerializedObject(newAnchor);
        SerializedProperty source = new SerializedObject(oldAnchor).GetIterator();
        bool enterChildren = true;
        while (source.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (source.propertyPath != SCRIPT_PROPERTY)
            {
                target.CopyFromSerializedProperty(source);
            }
        }

        target.ApplyModifiedPropertiesWithoutUndo();
        foreach (Component component in portal.GetComponentsInChildren<Component>(true))
        {
            if (component != oldAnchor && component != newAnchor)
            {
                RedirectReferences(component, oldAnchor, newAnchor);
            }
        }

        Object.DestroyImmediate(oldAnchor);
        return newAnchor;
    }

    private static void RedirectReferences(Component component, Object from, Object to)
    {
        SerializedObject serialized = new SerializedObject(component);
        SerializedProperty property = serialized.GetIterator();
        while (property.Next(true))
        {
            if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == from)
            {
                property.objectReferenceValue = to;
            }
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // Tuong den mau trang: khong co nen toi thi khong doc duoc chu
    private static void CreateLabelBack(Transform label, Vector2 textSize)
    {
        GameObject back = GameObject.CreatePrimitive(PrimitiveType.Quad);
        back.name = "Back";
        Object.DestroyImmediate(back.GetComponent<Collider>());
        back.transform.SetParent(label, false);
        back.transform.localPosition = Vector3.forward * LABEL_BACK_OFFSET;
        back.transform.localScale = new Vector3(textSize.x + LABEL_PADDING * 2f, textSize.y + LABEL_PADDING, 1f);

        Renderer backRenderer = back.GetComponent<Renderer>();
        backRenderer.sharedMaterial = LoadOrCreateLabelBackMaterial();
        backRenderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Material LoadOrCreateLabelBackMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(LABEL_BACK_MATERIAL_PATH);
        if (material != null)
        {
            return material;
        }

        material = new Material(Shader.Find(UNLIT_SHADER));
        material.SetColor(BASE_COLOR_PROPERTY, LABEL_BACK_COLOR);
        AssetDatabase.CreateAsset(material, LABEL_BACK_MATERIAL_PATH);
        return material;
    }

    private static Material LoadOrCreatePortalMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(PORTAL_MATERIAL_PATH);
        if (material != null)
        {
            return material;
        }

        material = new Material(AssetDatabase.LoadAssetAtPath<Material>(PAD_MATERIAL_PATH));
        material.SetColor(BASE_COLOR_PROPERTY, PORTAL_COLOR);
        material.SetColor(COLOR_PROPERTY, PORTAL_COLOR);
        AssetDatabase.CreateAsset(material, PORTAL_MATERIAL_PATH);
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

    private static GameObject FindRoot(Scene scene, string rootName)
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
