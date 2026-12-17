using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Dung minimap chu nhat tren tay cam trai (nut Y) kieu ban do dan duong: MinimapPainter ve lop duong di / cong trinh / cay,
// them cham xanh tai moi pad / cong teleport va nhan ten tung cho (lay tu Data/Minimap/MinimapLabels.asset).
// Chay lai sau khi doi / them pad, dung lai cong, hay Apply Quest Optimizations (TempleAreaCulling cho biet pad nao thuoc khu nao).
// Minimap dung lai tu dau moi lan chay (chinh tay se mat); chu thich nut tay cam cung dung lai de co dong "Y Map"
public static class MinimapBuilder
{
    private const string MENU_BUILD = "Tools/DenMau/Build Minimap";
    private const string DIALOG_TITLE = "Build Minimap";
    private const string DIALOG_OK = "OK";
    private const string UNDO_NAME = "Build Minimap";

    private const string TEXTURE_FOLDER_PARENT = "Assets/_Denmau/Textures";
    private const string TEXTURE_FOLDER_NAME = "Minimap";
    private const string TEXTURE_FOLDER = TEXTURE_FOLDER_PARENT + "/" + TEXTURE_FOLDER_NAME;
    private const string GROUNDS_MAP_PATH = TEXTURE_FOLDER + "/Minimap_Grounds.png";
    private const string TEMPLE_MAP_PATH = TEXTURE_FOLDER + "/Minimap_Temple.png";
    private const string CIRCLE_PATH = TEXTURE_FOLDER + "/MinimapCircle.png";
    private const string ARROW_PATH = TEXTURE_FOLDER + "/MinimapArrow.png";
    private const string LABEL_FOLDER_PARENT = "Assets/_Denmau/Data";
    private const string LABEL_FOLDER_NAME = "Minimap";
    private const string LABEL_SET_PATH = LABEL_FOLDER_PARENT + "/" + LABEL_FOLDER_NAME + "/MinimapLabels.asset";

    private const int MAP_MAX_SIZE = 1024;
    private const int ICON_PIXELS = 256;
    private const int ICON_SUPERSAMPLE = 4;
    private const float GROUNDS_MARGIN = 4f;
    private const float TEMPLE_MARGIN = 1f;
    private const float GROUNDS_RAY_LIFT = 5f;
    // Tia bat dau duoi xa / lintel: thay tuong va do dac, bo mai
    private const float INTERIOR_CUT_HEIGHT = 2f;
    private const float RAY_DEPTH_PADDING = 1f;

    private const string ROOT_NAME = "Minimap";
    // Canvas 480 x 340 don vi, 1 don vi = 0.5 mm: khung 24 x 17 cm tren tay
    private const float CANVAS_WIDTH = 480f;
    private const float CANVAS_HEIGHT = 340f;
    private const float CANVAS_SCALE = 0.0005f;
    private const float FRAME_BORDER = 8f;
    private const float VIEW_HALF_HEIGHT = (CANVAS_HEIGHT - FRAME_BORDER * 2f) * 0.5f;
    private const float ARROW_SIZE = 30f;
    private const float ARROW_OUTLINE = 8f;
    private const float DOT_SIZE = 13f;
    private const float DOT_OUTLINE = 4f;
    private const float PORTAL_DOT_SCALE = 1.5f;
    private const float LABEL_FONT_SIZE = 17f;
    private const float LABEL_WIDTH = 220f;
    private const float LABEL_HEIGHT = 40f;
    private const float SHADOW_OFFSET = 1.5f;
    private const float TITLE_FONT_SIZE = 20f;
    private const float TITLE_MARGIN = 10f;
    private const float COMPASS_SIZE = 50f;
    private const float COMPASS_MARGIN = 10f;
    private const float NEEDLE_SIZE = 22f;
    private const float NEEDLE_OFFSET = -4f;
    private const float NORTH_FONT_SIZE = 14f;
    private const float NORTH_OFFSET = 15f;
    private const string NORTH_TEXT = "N";
    private const string GROUNDS_TITLE = "Temple Grounds";
    private const string TEMPLE_TITLE = "Main Temple";
    private const string ENTRANCE_LABEL = "Main Temple";
    private const string EXIT_LABEL = "Exit";
    // Nhan cong dat lech len 1 chut de khong de len cham
    private const float PORTAL_LABEL_OFFSET = 18f;
    // Tren va truoc tay cam, nghieng ve phia mat nguoi choi
    private static readonly Vector3 MOUNT_POSITION = new Vector3(0f, 0.09f, 0.06f);
    private static readonly Vector3 MOUNT_ROTATION = new Vector3(50f, 0f, 0f);
    private const float GROUNDS_VIEW_RADIUS = 30f;
    private const float TEMPLE_VIEW_RADIUS = 7f;

    private static readonly Color FRAME_COLOR = new Color(0.06f, 0.07f, 0.08f, 0.95f);
    private static readonly Color VIEWPORT_COLOR = new Color32(28, 32, 36, 255);
    private static readonly Color DOT_COLOR = new Color(0.2f, 0.9f, 0.35f, 1f);
    private static readonly Color OUTLINE_COLOR = new Color(0.05f, 0.05f, 0.05f, 1f);
    private static readonly Color ARROW_COLOR = new Color(1f, 0.85f, 0.2f, 1f);
    private static readonly Color SHADOW_COLOR = new Color(0f, 0f, 0f, 0.85f);
    private static readonly Color COMPASS_COLOR = new Color(0f, 0f, 0f, 0.7f);
    private static readonly Color NEEDLE_COLOR = new Color(0.9f, 0.25f, 0.2f, 1f);

    // Ten object lay tu model (glTF giu ten node), chu tieng Anh: nguoi dung sua trong asset
    private static readonly string[,] DEFAULT_LABELS =
    {
        { "Front Hall", "nhachinhtruoc", "0" },
        { "Rear Hall", "nhachinhsau", "0" },
        { "Left Wing", "nhaphutrai", "0" },
        { "Right Wing", "nhaphuphai", "0" },
        { "Storehouse", "nhakho", "0" },
        { "Restroom", "nhavs", "0" },
        { "Incense House", "nhadotnhang", "0" },
        { "Rock Garden", "hon non bo", "0" },
        { "Flagpole", "CotCo", "0" },
        { "Tomb", "phanmo", "0" },
        { "Garden", "tieucanh", "0" },
        { "Old Vehicles", "Xe", "0" },
        { "Main Altar", "banthoto", "1" },
        { "Left Altar", "banthotrai2 1", "1" },
        { "Right Altar", "banthophai2 1", "1" },
        { "Palanquin", "KIEU", "1" },
        { "Great Bell", "chuongto", "1" },
        { "Donation Box", "homcongduc", "1" },
    };

    private sealed class AreaMap
    {
        public Vector2 Center;
        public float Size;
        public float Floor;
        public Texture2D Texture;
        public string PaintNote;
        public List<Vector3> Pads = new List<Vector3>();
        public List<Vector3> Portals = new List<Vector3>();
        public List<KeyValuePair<string, Vector3>> Labels = new List<KeyValuePair<string, Vector3>>();
    }

    [MenuItem(MENU_BUILD)]
    private static void BuildFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Stop Play Mode first.", DIALOG_OK);
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        XROrigin rig = TempleTourSetupMenu.FindInScene<XROrigin>(scene);
        InputReader inputReader = TempleTourSetupMenu.FindInScene<InputReader>(scene);
        TempleAreaCulling culling = TempleTourSetupMenu.FindInScene<TempleAreaCulling>(scene);
        VrMenuPanel menuPanel = TempleTourSetupMenu.FindInScene<VrMenuPanel>(scene);
        GameObject grounds = TempleTourSetupMenu.FindGrounds(scene);
        GameObject temple = TempleTourSetupMenu.FindTemple(scene);
        Transform leftHand = rig != null ? ControllerHintBuilder.FindDeep(rig.transform, ControllerHintBuilder.LEFT_CONTROLLER_NAME) : null;
        if (rig == null || rig.Camera == null || leftHand == null || inputReader == null || culling == null || grounds == null || temple == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE,
                "Needed: XR Origin with Left Controller, InputReader, DENMAU, den_chinh_den_mau and TempleAreaCulling (run Apply Quest Optimizations first).",
                DIALOG_OK);
            return;
        }

        EnsureFolder(TEXTURE_FOLDER_PARENT, TEXTURE_FOLDER_NAME);
        EnsureFolder(LABEL_FOLDER_PARENT, LABEL_FOLDER_NAME);
        MinimapLabelSet labelSet = LoadOrCreateLabelSet();
        Sprite circle = CreateIcon(CIRCLE_PATH, IsInsideCircle);
        Sprite arrow = CreateIcon(ARROW_PATH, IsInsideArrow);

        SerializedObject cullingData = new SerializedObject(culling);
        AreaMap groundsMap = CollectArea(cullingData, "groundsObjects", "portalsIntoTemple");
        AreaMap templeMap = CollectArea(cullingData, "templeObjects", "portalsToGrounds");
        PaintArea(scene, grounds, groundsMap, false, GROUNDS_MAP_PATH);
        PaintArea(scene, temple, templeMap, true, TEMPLE_MAP_PATH);

        List<string> missingLabels = new List<string>();
        CollectLabels(labelSet, grounds, false, groundsMap, missingLabels);
        CollectLabels(labelSet, temple, true, templeMap, missingLabels);

        MinimapPanel panel = BuildUi(rig, leftHand, inputReader, culling, circle, arrow, groundsMap, templeMap);
        string hints = ControllerHintBuilder.Build(rig, menuPanel);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeObject = panel;

        string missingNote = missingLabels.Count > 0
            ? $"\nLabels skipped (object not found): {string.Join(", ", missingLabels)}."
            : string.Empty;
        EditorUtility.DisplayDialog(DIALOG_TITLE,
            "Minimap built on the left controller (button Y, key M in the Editor).\n" +
            $"Grounds: {groundsMap.Pads.Count} pads, {groundsMap.Portals.Count} portal(s), {groundsMap.Labels.Count} labels, map {groundsMap.Size:F0} m ({groundsMap.PaintNote}).\n" +
            $"Main temple: {templeMap.Pads.Count} pads, {templeMap.Portals.Count} portal(s), {templeMap.Labels.Count} labels, map {templeMap.Size:F0} m ({templeMap.PaintNote}).\n" +
            $"Controller hints rebuilt: {hints}{missingNote}\n" +
            $"Edit place names in {LABEL_SET_PATH}.\nPress Ctrl+S to save the scene.", DIALOG_OK);
    }

    // Pad thuoc khu nao lay theo nhom TempleAreaCulling bat / tat; cong nam o khu ma no dua di (cong vao den nam ngoai san)
    private static AreaMap CollectArea(SerializedObject cullingData, string objectsProperty, string portalsProperty)
    {
        AreaMap area = new AreaMap();
        SerializedProperty objects = cullingData.FindProperty(objectsProperty);
        for (int i = 0; i < objects.arraySize; i++)
        {
            GameObject item = objects.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
            if (item == null)
            {
                continue;
            }

            foreach (TeleportationAnchor anchor in item.GetComponentsInChildren<TeleportationAnchor>(true))
            {
                if (!(anchor is TemplePortalAnchor))
                {
                    area.Pads.Add(anchor.transform.position);
                }
            }
        }

        SerializedProperty portals = cullingData.FindProperty(portalsProperty);
        for (int i = 0; i < portals.arraySize; i++)
        {
            TemplePortalAnchor portal = portals.GetArrayElementAtIndex(i).objectReferenceValue as TemplePortalAnchor;
            if (portal != null)
            {
                area.Portals.Add(portal.transform.position);
            }
        }

        return area;
    }

    // Chi de lai model can ve + mat troi: pad, rig, chim, den dem, model kia (chong toa do) deu tat tam de tia / NavMesh khong trung
    private static void PaintArea(Scene scene, GameObject model, AreaMap area, bool isInterior, string path)
    {
        Bounds bounds = GetAreaBounds(model, area);
        area.Center = new Vector2(bounds.center.x, bounds.center.z);
        area.Size = Mathf.Max(bounds.size.x, bounds.size.z) + (isInterior ? TEMPLE_MARGIN : GROUNDS_MARGIN) * 2f;
        area.Floor = GetFloorHeight(area, bounds);

        List<Vector3> seeds = new List<Vector3>(area.Pads);
        seeds.AddRange(area.Portals);
        MinimapPainter.Request request = new MinimapPainter.Request
        {
            Model = model,
            Center = area.Center,
            Size = area.Size,
            RayTop = isInterior ? area.Floor + INTERIOR_CUT_HEIGHT : bounds.max.y + GROUNDS_RAY_LIFT,
            RayBottom = bounds.min.y - RAY_DEPTH_PADDING,
            IsInterior = isInterior,
            FloorHeight = area.Floor,
            Seeds = seeds,
            Path = path,
        };

        List<GameObject> hidden = new List<GameObject>();
        bool modelWasActive = model.activeSelf;
        try
        {
            HideOtherRoots(scene, model, hidden);
            model.SetActive(true);
            area.PaintNote = MinimapPainter.Paint(request);
        }
        finally
        {
            model.SetActive(modelWasActive);
            foreach (GameObject item in hidden)
            {
                item.SetActive(true);
            }

            Physics.SyncTransforms();
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        ConfigureTexture(path, false, MAP_MAX_SIZE);
        area.Texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Pad nam tren san: lay pad thap nhat lam mat san, khong co pad thi lay day model
    private static float GetFloorHeight(AreaMap area, Bounds bounds)
    {
        float floor = float.MaxValue;
        foreach (Vector3 pad in area.Pads)
        {
            floor = Mathf.Min(floor, pad.y);
        }

        return floor < float.MaxValue ? floor : bounds.min.y;
    }

    private static Bounds GetAreaBounds(GameObject model, AreaMap area)
    {
        Bounds bounds = new Bounds(model.transform.position, Vector3.zero);
        if (TryGetRendererBounds(model, out Bounds modelBounds))
        {
            bounds = modelBounds;
        }

        foreach (Vector3 point in area.Pads)
        {
            bounds.Encapsulate(point);
        }

        foreach (Vector3 point in area.Portals)
        {
            bounds.Encapsulate(point);
        }

        return bounds;
    }

    private static bool TryGetRendererBounds(GameObject target, out Bounds bounds)
    {
        bounds = new Bounds(target.transform.position, Vector3.zero);
        bool hasBounds = false;
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
                continue;
            }

            bounds.Encapsulate(renderer.bounds);
        }

        return hasBounds;
    }

    private static void HideOtherRoots(Scene scene, GameObject model, List<GameObject> hidden)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root == model || !root.activeSelf || HasDirectionalLight(root))
            {
                continue;
            }

            root.SetActive(false);
            hidden.Add(root);
        }
    }

    private static bool HasDirectionalLight(GameObject root)
    {
        foreach (Light light in root.GetComponentsInChildren<Light>(true))
        {
            if (light.type == LightType.Directional)
            {
                return true;
            }
        }

        return false;
    }

    private static MinimapLabelSet LoadOrCreateLabelSet()
    {
        MinimapLabelSet labelSet = AssetDatabase.LoadAssetAtPath<MinimapLabelSet>(LABEL_SET_PATH);
        if (labelSet != null)
        {
            return labelSet;
        }

        List<MinimapLabelSet.Entry> entries = new List<MinimapLabelSet.Entry>();
        for (int i = 0; i < DEFAULT_LABELS.GetLength(0); i++)
        {
            entries.Add(new MinimapLabelSet.Entry(DEFAULT_LABELS[i, 0], DEFAULT_LABELS[i, 1], DEFAULT_LABELS[i, 2] == "1"));
        }

        labelSet = ScriptableObject.CreateInstance<MinimapLabelSet>();
        labelSet.SetEntries(entries);
        AssetDatabase.CreateAsset(labelSet, LABEL_SET_PATH);
        AssetDatabase.SaveAssets();
        return labelSet;
    }

    // Nhan dat o tam hop bao cua object (ca cac con); cong teleport them nhan rieng
    private static void CollectLabels(MinimapLabelSet labelSet, GameObject model, bool isInterior, AreaMap area, List<string> missing)
    {
        foreach (MinimapLabelSet.Entry entry in labelSet.Entries)
        {
            if (entry.InMainTemple != isInterior || string.IsNullOrEmpty(entry.Text) || string.IsNullOrEmpty(entry.ObjectName))
            {
                continue;
            }

            Transform target = ControllerHintBuilder.FindDeep(model.transform, entry.ObjectName);
            if (target == null)
            {
                missing.Add(entry.ObjectName);
                continue;
            }

            Vector3 position = TryGetRendererBounds(target.gameObject, out Bounds bounds) ? bounds.center : target.position;
            area.Labels.Add(new KeyValuePair<string, Vector3>(entry.Text, position));
        }
    }

    private static MinimapPanel BuildUi(XROrigin rig, Transform leftHand, InputReader inputReader, TempleAreaCulling culling,
        Sprite circle, Sprite arrow, AreaMap groundsMap, AreaMap templeMap)
    {
        ControllerHintBuilder.DestroyChild(leftHand, ROOT_NAME);
        GameObject root = new GameObject(ROOT_NAME);
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        root.transform.SetParent(leftHand, false);
        root.transform.SetLocalPositionAndRotation(MOUNT_POSITION, Quaternion.Euler(MOUNT_ROTATION));

        // Khong co GraphicRaycaster: chi de xem, tia tay cam khong bam vao
        Vector2 canvasSize = new Vector2(CANVAS_WIDTH, CANVAS_HEIGHT);
        RectTransform canvasRect = CreateRect("MinimapCanvas", root.transform, canvasSize);
        Canvas canvas = canvasRect.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = rig.Camera;
        canvasRect.sizeDelta = canvasSize;
        canvasRect.localScale = Vector3.one * CANVAS_SCALE;
        canvasRect.localPosition = Vector3.zero;
        canvasRect.localRotation = Quaternion.identity;

        CreateImage("Frame", canvasRect, null, FRAME_COLOR, canvasSize);
        Vector2 viewportSize = canvasSize - Vector2.one * (FRAME_BORDER * 2f);
        Image viewport = CreateImage("Viewport", canvasRect, null, VIEWPORT_COLOR, viewportSize);
        // RectMask2D cat theo khung chu nhat, khong can stencil nhu Mask
        viewport.gameObject.AddComponent<RectMask2D>();

        RectTransform mapPivot = CreateRect("MapPivot", viewport.rectTransform, Vector2.zero);
        List<RectTransform> groundsLabels = new List<RectTransform>();
        List<RectTransform> templeLabels = new List<RectTransform>();
        RectTransform groundsContent = CreateAreaContent("GroundsMap", mapPivot, groundsMap, circle, GROUNDS_VIEW_RADIUS, ENTRANCE_LABEL, groundsLabels);
        RectTransform templeContent = CreateAreaContent("TempleMap", mapPivot, templeMap, circle, TEMPLE_VIEW_RADIUS, EXIT_LABEL, templeLabels);
        templeContent.gameObject.SetActive(false);

        Image arrowOutline = CreateImage("PlayerArrow", viewport.rectTransform, arrow, OUTLINE_COLOR, Vector2.one * (ARROW_SIZE + ARROW_OUTLINE));
        CreateImage("Fill", arrowOutline.rectTransform, arrow, ARROW_COLOR, Vector2.one * ARROW_SIZE);

        GameObject groundsTitle = CreateTitle("GroundsTitle", viewport.rectTransform, GROUNDS_TITLE);
        GameObject templeTitle = CreateTitle("TempleTitle", viewport.rectTransform, TEMPLE_TITLE);
        templeTitle.SetActive(false);
        RectTransform northPivot = CreateCompass(viewport.rectTransform, circle, arrow);

        MinimapPanel panel = Undo.AddComponent<MinimapPanel>(root);
        SerializedObject serialized = new SerializedObject(panel);
        serialized.FindProperty("inputReader").objectReferenceValue = inputReader;
        serialized.FindProperty("areaCulling").objectReferenceValue = culling;
        serialized.FindProperty("head").objectReferenceValue = rig.Camera.transform;
        serialized.FindProperty("mapRoot").objectReferenceValue = canvasRect.gameObject;
        serialized.FindProperty("mapPivot").objectReferenceValue = mapPivot;
        serialized.FindProperty("northPivot").objectReferenceValue = northPivot;
        serialized.FindProperty("playerArrow").objectReferenceValue = arrowOutline.rectTransform;
        serialized.FindProperty("viewHalfExtent").floatValue = VIEW_HALF_HEIGHT;
        SetArea(serialized, "groundsArea", groundsContent, groundsTitle, groundsLabels, groundsMap.Center, GROUNDS_VIEW_RADIUS);
        SetArea(serialized, "templeArea", templeContent, templeTitle, templeLabels, templeMap.Center, TEMPLE_VIEW_RADIUS);
        serialized.ApplyModifiedProperties();

        // Tat san: nut Y moi hien
        canvasRect.gameObject.SetActive(false);
        return panel;
    }

    // Cham va chu co kich thuoc co dinh tren khung: doi ra met theo ti le phong cua khu (MapPivot nhan VIEW_HALF_HEIGHT / viewRadius)
    private static RectTransform CreateAreaContent(string objectName, RectTransform parent, AreaMap area, Sprite circle, float viewRadius,
        string portalLabel, List<RectTransform> labels)
    {
        float unitsToMeters = viewRadius / VIEW_HALF_HEIGHT;
        RectTransform content = CreateRect(objectName, parent, Vector2.one * area.Size);
        RawImage image = content.gameObject.AddComponent<RawImage>();
        image.texture = area.Texture;
        image.raycastTarget = false;

        foreach (Vector3 pad in area.Pads)
        {
            CreateDot(content, circle, area.Center, pad, DOT_SIZE * unitsToMeters, unitsToMeters);
        }

        foreach (Vector3 portal in area.Portals)
        {
            CreateDot(content, circle, area.Center, portal, DOT_SIZE * PORTAL_DOT_SCALE * unitsToMeters, unitsToMeters);
        }

        // Nhan ve sau cham: chu de len cham chu khong bi cham che
        foreach (KeyValuePair<string, Vector3> label in area.Labels)
        {
            labels.Add(CreateLabel(content, label.Key, ToMapPosition(area.Center, label.Value), unitsToMeters));
        }

        foreach (Vector3 portal in area.Portals)
        {
            Vector2 position = ToMapPosition(area.Center, portal) + Vector2.up * (PORTAL_LABEL_OFFSET * unitsToMeters);
            labels.Add(CreateLabel(content, portalLabel, position, unitsToMeters));
        }

        return content;
    }

    private static Vector2 ToMapPosition(Vector2 center, Vector3 worldPosition)
    {
        return new Vector2(worldPosition.x - center.x, worldPosition.z - center.y);
    }

    private static void CreateDot(RectTransform content, Sprite circle, Vector2 center, Vector3 worldPosition, float size, float unitsToMeters)
    {
        Image outline = CreateImage("Dot", content, circle, OUTLINE_COLOR, Vector2.one * (size + DOT_OUTLINE * unitsToMeters));
        outline.rectTransform.anchoredPosition = ToMapPosition(center, worldPosition);
        CreateImage("Fill", outline.rectTransform, circle, DOT_COLOR, Vector2.one * size);
    }

    // Goc nhan la diem xoay giu chu thang dung (MinimapPanel xoay nguoc ban do); bong den lech xuong duoi de doc duoc tren nen sang
    private static RectTransform CreateLabel(RectTransform content, string text, Vector2 position, float unitsToMeters)
    {
        RectTransform label = CreateRect($"Label_{text}", content, Vector2.zero);
        label.anchoredPosition = position;
        Vector2 size = new Vector2(LABEL_WIDTH, LABEL_HEIGHT) * unitsToMeters;
        Vector2 shadowOffset = new Vector2(SHADOW_OFFSET, -SHADOW_OFFSET) * unitsToMeters;
        CreateText("Shadow", label, text, LABEL_FONT_SIZE * unitsToMeters, SHADOW_COLOR, size, shadowOffset, TextAlignmentOptions.Center);
        CreateText("Text", label, text, LABEL_FONT_SIZE * unitsToMeters, Color.white, size, Vector2.zero, TextAlignmentOptions.Center);
        return label;
    }

    private static GameObject CreateTitle(string objectName, RectTransform viewport, string text)
    {
        Vector2 size = new Vector2(LABEL_WIDTH, LABEL_HEIGHT);
        RectTransform title = CreateRect(objectName, viewport, size);
        title.anchorMin = Vector2.zero;
        title.anchorMax = Vector2.zero;
        title.pivot = Vector2.zero;
        title.anchoredPosition = Vector2.one * TITLE_MARGIN;
        Vector2 shadowOffset = new Vector2(SHADOW_OFFSET, -SHADOW_OFFSET);
        CreateText("Shadow", title, text, TITLE_FONT_SIZE, SHADOW_COLOR, size, shadowOffset, TextAlignmentOptions.BottomLeft);
        TextMeshProUGUI label = CreateText("Text", title, text, TITLE_FONT_SIZE, Color.white, size, Vector2.zero, TextAlignmentOptions.BottomLeft);
        label.fontStyle = FontStyles.Bold;
        return title.gameObject;
    }

    // La ban o goc tren phai: kim do + chu N xoay cung ban do
    private static RectTransform CreateCompass(RectTransform viewport, Sprite circle, Sprite arrow)
    {
        Image background = CreateImage("Compass", viewport, circle, COMPASS_COLOR, Vector2.one * COMPASS_SIZE);
        RectTransform backgroundRect = background.rectTransform;
        backgroundRect.anchorMin = Vector2.one;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.pivot = Vector2.one;
        backgroundRect.anchoredPosition = -Vector2.one * COMPASS_MARGIN;

        RectTransform northPivot = CreateRect("NorthPivot", backgroundRect, Vector2.zero);
        Image needle = CreateImage("Needle", northPivot, arrow, NEEDLE_COLOR, Vector2.one * NEEDLE_SIZE);
        needle.rectTransform.anchoredPosition = new Vector2(0f, NEEDLE_OFFSET);
        TextMeshProUGUI north = CreateText("N", northPivot, NORTH_TEXT, NORTH_FONT_SIZE, Color.white, Vector2.one * NORTH_FONT_SIZE * 2f,
            new Vector2(0f, NORTH_OFFSET), TextAlignmentOptions.Center);
        north.fontStyle = FontStyles.Bold;
        return northPivot;
    }

    private static TextMeshProUGUI CreateText(string objectName, Transform parent, string text, float fontSize, Color color,
        Vector2 size, Vector2 position, TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(objectName, parent, size);
        rect.anchoredPosition = position;
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
        return label;
    }

    private static void SetArea(SerializedObject panel, string areaProperty, RectTransform content, GameObject title,
        List<RectTransform> labels, Vector2 center, float viewRadius)
    {
        panel.FindProperty(areaProperty + ".content").objectReferenceValue = content;
        panel.FindProperty(areaProperty + ".title").objectReferenceValue = title;
        AmbienceSetupMenu.AssignArray(panel, areaProperty + ".labels", labels);
        panel.FindProperty(areaProperty + ".worldCenter").vector2Value = center;
        panel.FindProperty(areaProperty + ".viewRadius").floatValue = viewRadius;
    }

    private static RectTransform CreateRect(string objectName, Transform parent, Vector2 size)
    {
        GameObject item = new GameObject(objectName, typeof(RectTransform));
        item.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)item.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = Vector2.zero;
        return rect;
    }

    private static Image CreateImage(string objectName, Transform parent, Sprite sprite, Color color, Vector2 size)
    {
        Image image = CreateRect(objectName, parent, size).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void EnsureFolder(string parent, string folderName)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + folderName))
        {
            AssetDatabase.CreateFolder(parent, folderName);
        }
    }

    // Icon trang ve bang code (khong can file ngoai), mau nhuom bang Image.color
    private static Sprite CreateIcon(string path, System.Func<float, float, bool> isInside)
    {
        Texture2D icon = new Texture2D(ICON_PIXELS, ICON_PIXELS, TextureFormat.RGBA32, false);
        float step = 1f / (ICON_PIXELS * ICON_SUPERSAMPLE);
        for (int y = 0; y < ICON_PIXELS; y++)
        {
            for (int x = 0; x < ICON_PIXELS; x++)
            {
                int covered = 0;
                for (int sy = 0; sy < ICON_SUPERSAMPLE; sy++)
                {
                    for (int sx = 0; sx < ICON_SUPERSAMPLE; sx++)
                    {
                        float u = (x * ICON_SUPERSAMPLE + sx + 0.5f) * step;
                        float v = (y * ICON_SUPERSAMPLE + sy + 0.5f) * step;
                        covered += isInside(u, v) ? 1 : 0;
                    }
                }

                float alpha = covered / (float)(ICON_SUPERSAMPLE * ICON_SUPERSAMPLE);
                icon.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        icon.Apply();
        File.WriteAllBytes(path, icon.EncodeToPNG());
        Object.DestroyImmediate(icon);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        ConfigureTexture(path, true, ICON_PIXELS);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static bool IsInsideCircle(float u, float v)
    {
        float dx = u - 0.5f;
        float dy = v - 0.5f;
        return dx * dx + dy * dy <= 0.25f;
    }

    // Mui ten chi len (kieu dinh vi): dinh tren, 2 canh duoi va khe lom o giua day
    private static bool IsInsideArrow(float u, float v)
    {
        Vector2 point = new Vector2(u, v);
        Vector2 tip = new Vector2(0.5f, 0.95f);
        Vector2 right = new Vector2(0.85f, 0.08f);
        Vector2 notch = new Vector2(0.5f, 0.3f);
        Vector2 left = new Vector2(0.15f, 0.08f);
        return IsInsideTriangle(point, tip, right, notch) || IsInsideTriangle(point, tip, notch, left);
    }

    private static bool IsInsideTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(point, a, b);
        float d2 = Cross(point, b, c);
        float d3 = Cross(point, c, a);
        bool hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
        bool hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(hasNegative && hasPositive);
    }

    private static float Cross(Vector2 point, Vector2 a, Vector2 b)
    {
        return (point.x - b.x) * (a.y - b.y) - (a.x - b.x) * (point.y - b.y);
    }

    private static void ConfigureTexture(string path, bool isSprite, int maxSize)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            return;
        }

        importer.textureType = isSprite ? TextureImporterType.Sprite : TextureImporterType.Default;
        if (isSprite)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
        }

        importer.sRGBTexture = true;
        // Canvas tren tay thu nho anh rat nhieu: can mipmap de khoi nhap nhay
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = maxSize;
        // Ban do toan mang mau phang: nen chat luong cao de mep duong khong bi lem
        importer.textureCompression = isSprite ? TextureImporterCompression.Compressed : TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }
}
