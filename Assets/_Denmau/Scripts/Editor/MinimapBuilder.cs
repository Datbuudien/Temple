using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Dung minimap tron tren tay cam trai (nut Y): chup anh tu tren xuong cho tung khu, dat cham xanh tai moi pad / cong teleport.
// Noi that den chinh chup voi camera dat duoi mai (cat o FLOOR + INTERIOR_CUT_HEIGHT) de thay mat bang ben trong.
// Chay lai sau khi doi / them pad, dung lai cong, hay Apply Quest Optimizations (TempleAreaCulling cho biet pad nao thuoc khu nao).
// Minimap dung lai tu dau moi lan chay (chinh tay se mat)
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

    // Chup 2048 roi import toi da 1024: Unity thu nho lai = khu rang cua
    private const int CAPTURE_PIXELS = 2048;
    private const int MAP_MAX_SIZE = 1024;
    private const int ICON_PIXELS = 256;
    private const int ICON_SUPERSAMPLE = 4;
    // Chup voi LOD net nhat: camera truc giao thay vat rat nho nen se chon muc tho
    private const float CAPTURE_LOD_BIAS = 20f;
    private const float GROUNDS_MARGIN = 4f;
    private const float TEMPLE_MARGIN = 1f;
    private const float GROUNDS_CAMERA_LIFT = 5f;
    // Duoi xa nhat cua xa / lintel de thay tuong, bo mai
    private const float INTERIOR_CUT_HEIGHT = 2f;
    private const float CAPTURE_DEPTH_PADDING = 1f;
    private static readonly Color MAP_BACKGROUND = new Color(0.16f, 0.2f, 0.15f, 1f);

    private const string ROOT_NAME = "Minimap";
    // Canvas 400 x 400 don vi, rong 0.2 m tren tay
    private const float CANVAS_SIZE = 400f;
    private const float MAP_DIAMETER_METERS = 0.2f;
    private const float FRAME_SIZE = 400f;
    private const float RADAR_RADIUS = 190f;
    private const float ARROW_SIZE = 38f;
    private const float DOT_SIZE = 16f;
    private const float PORTAL_DOT_SCALE = 1.4f;
    private const float NORTH_RADIUS = 168f;
    private const float NORTH_SIZE = 34f;
    private const float NORTH_FONT_SIZE = 26f;
    private const string NORTH_TEXT = "N";
    // Tren va truoc tay cam, nghieng ve phia mat nguoi choi
    private static readonly Vector3 MOUNT_POSITION = new Vector3(0f, 0.06f, 0.04f);
    private static readonly Vector3 MOUNT_ROTATION = new Vector3(50f, 0f, 0f);
    private const float GROUNDS_VIEW_RADIUS = 30f;
    private const float TEMPLE_VIEW_RADIUS = 7f;

    private static readonly Color FRAME_COLOR = new Color(0.08f, 0.08f, 0.08f, 0.9f);
    private static readonly Color DOT_COLOR = new Color(0.2f, 0.9f, 0.3f, 1f);
    private static readonly Color ARROW_COLOR = new Color(1f, 0.85f, 0.2f, 1f);
    private static readonly Color NORTH_BACKGROUND = new Color(0f, 0f, 0f, 0.6f);

    private sealed class AreaMap
    {
        public Vector2 Center;
        public float Size;
        public Texture2D Texture;
        public List<Vector3> Pads = new List<Vector3>();
        public List<Vector3> Portals = new List<Vector3>();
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

        EnsureFolder();
        Sprite circle = CreateIcon(CIRCLE_PATH, IsInsideCircle);
        Sprite arrow = CreateIcon(ARROW_PATH, IsInsideArrow);

        SerializedObject cullingData = new SerializedObject(culling);
        AreaMap groundsMap = CollectArea(cullingData, "groundsObjects", "portalsIntoTemple");
        AreaMap templeMap = CollectArea(cullingData, "templeObjects", "portalsToGrounds");
        CaptureGrounds(scene, grounds, groundsMap);
        CaptureTemple(scene, temple, templeMap);

        MinimapPanel panel = BuildUi(rig, leftHand, inputReader, culling, circle, arrow, groundsMap, templeMap);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeObject = panel;
        EditorUtility.DisplayDialog(DIALOG_TITLE,
            $"Minimap built on the left controller (button Y, key M in the Editor).\n" +
            $"Grounds: {groundsMap.Pads.Count} pads, {groundsMap.Portals.Count} portal(s), map {groundsMap.Size:F0} m.\n" +
            $"Main temple: {templeMap.Pads.Count} pads, {templeMap.Portals.Count} portal(s), map {templeMap.Size:F0} m.\n" +
            "Press Ctrl+S to save the scene.", DIALOG_OK);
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

    private static void CaptureGrounds(Scene scene, GameObject model, AreaMap area)
    {
        Bounds bounds = GetAreaBounds(model, area);
        SetSquare(area, bounds, GROUNDS_MARGIN);
        float top = bounds.max.y + GROUNDS_CAMERA_LIFT;
        area.Texture = Capture(scene, model, area, top, bounds.min.y - CAPTURE_DEPTH_PADDING, GROUNDS_MAP_PATH);
    }

    private static void CaptureTemple(Scene scene, GameObject model, AreaMap area)
    {
        Bounds bounds = GetAreaBounds(model, area);
        SetSquare(area, bounds, TEMPLE_MARGIN);
        float floor = GetFloorHeight(area, bounds);
        area.Texture = Capture(scene, model, area, floor + INTERIOR_CUT_HEIGHT, floor - CAPTURE_DEPTH_PADDING, TEMPLE_MAP_PATH);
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
        bool hasBounds = false;
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
                continue;
            }

            bounds.Encapsulate(renderer.bounds);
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

    private static void SetSquare(AreaMap area, Bounds bounds, float margin)
    {
        area.Center = new Vector2(bounds.center.x, bounds.center.z);
        area.Size = Mathf.Max(bounds.size.x, bounds.size.z) + margin * 2f;
    }

    // Chi de lai model can chup + mat troi: pad, rig, chim, den dem, model kia (chong toa do) deu tat tam
    private static Texture2D Capture(Scene scene, GameObject model, AreaMap area, float top, float bottom, string path)
    {
        List<GameObject> hidden = new List<GameObject>();
        bool modelWasActive = model.activeSelf;
        float lodBias = QualitySettings.lodBias;
        GameObject cameraObject = new GameObject("MinimapCaptureCamera");
        cameraObject.hideFlags = HideFlags.HideAndDontSave;
        RenderTexture target = new RenderTexture(CAPTURE_PIXELS, CAPTURE_PIXELS, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        try
        {
            HideOtherRoots(scene, model, hidden);
            model.SetActive(true);
            QualitySettings.lodBias = CAPTURE_LOD_BIAS;

            Camera camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = area.Size * 0.5f;
            camera.aspect = 1f;
            camera.transform.SetPositionAndRotation(new Vector3(area.Center.x, top, area.Center.y), Quaternion.Euler(90f, 0f, 0f));
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = top - bottom;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = MAP_BACKGROUND;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            // Mai / tuong cao hon cho cat van do bong xuong san neu de bong
            cameraData.renderShadows = false;
            cameraData.renderPostProcessing = false;

            RenderPipeline.StandardRequest request = new RenderPipeline.StandardRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(camera, request))
            {
                RenderPipeline.SubmitRenderRequest(camera, request);
            }
            else
            {
                camera.targetTexture = target;
                camera.Render();
                camera.targetTexture = null;
            }

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            Texture2D image = new Texture2D(CAPTURE_PIXELS, CAPTURE_PIXELS, TextureFormat.RGB24, false, false);
            image.ReadPixels(new Rect(0, 0, CAPTURE_PIXELS, CAPTURE_PIXELS), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }
        finally
        {
            QualitySettings.lodBias = lodBias;
            model.SetActive(modelWasActive);
            foreach (GameObject item in hidden)
            {
                item.SetActive(true);
            }

            Object.DestroyImmediate(cameraObject);
            target.Release();
            Object.DestroyImmediate(target);
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        ConfigureTexture(path, false, MAP_MAX_SIZE);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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

    private static MinimapPanel BuildUi(XROrigin rig, Transform leftHand, InputReader inputReader, TempleAreaCulling culling,
        Sprite circle, Sprite arrow, AreaMap groundsMap, AreaMap templeMap)
    {
        ControllerHintBuilder.DestroyChild(leftHand, ROOT_NAME);
        GameObject root = new GameObject(ROOT_NAME);
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        root.transform.SetParent(leftHand, false);
        root.transform.SetLocalPositionAndRotation(MOUNT_POSITION, Quaternion.Euler(MOUNT_ROTATION));

        // Khong co GraphicRaycaster: chi de xem, tia tay cam khong bam vao
        RectTransform canvasRect = CreateRect("MinimapCanvas", root.transform, Vector2.one * CANVAS_SIZE);
        Canvas canvas = canvasRect.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasRect.sizeDelta = Vector2.one * CANVAS_SIZE;
        canvasRect.localScale = Vector3.one * (MAP_DIAMETER_METERS / CANVAS_SIZE);
        canvasRect.localPosition = Vector3.zero;
        canvasRect.localRotation = Quaternion.identity;

        CreateImage("Frame", canvasRect, circle, FRAME_COLOR, Vector2.one * FRAME_SIZE);
        Image maskImage = CreateImage("Mask", canvasRect, circle, MAP_BACKGROUND, Vector2.one * RADAR_RADIUS * 2f);
        Mask mask = maskImage.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        RectTransform mapPivot = CreateRect("MapPivot", maskImage.rectTransform, Vector2.zero);
        RectTransform groundsContent = CreateAreaContent("GroundsMap", mapPivot, groundsMap, circle, GROUNDS_VIEW_RADIUS);
        RectTransform templeContent = CreateAreaContent("TempleMap", mapPivot, templeMap, circle, TEMPLE_VIEW_RADIUS);
        templeContent.gameObject.SetActive(false);

        Image playerArrow = CreateImage("PlayerArrow", canvasRect, arrow, ARROW_COLOR, Vector2.one * ARROW_SIZE);
        RectTransform northPivot = CreateRect("NorthPivot", canvasRect, Vector2.zero);
        Image northBackground = CreateImage("North", northPivot, circle, NORTH_BACKGROUND, Vector2.one * NORTH_SIZE);
        northBackground.rectTransform.anchoredPosition = new Vector2(0f, NORTH_RADIUS);
        TextMeshProUGUI northLabel = CreateRect("Label", northBackground.rectTransform, Vector2.one * NORTH_SIZE).gameObject.AddComponent<TextMeshProUGUI>();
        northLabel.text = NORTH_TEXT;
        northLabel.fontSize = NORTH_FONT_SIZE;
        northLabel.fontStyle = FontStyles.Bold;
        northLabel.alignment = TextAlignmentOptions.Center;
        northLabel.color = Color.white;
        northLabel.raycastTarget = false;

        MinimapPanel panel = Undo.AddComponent<MinimapPanel>(root);
        SerializedObject serialized = new SerializedObject(panel);
        serialized.FindProperty("inputReader").objectReferenceValue = inputReader;
        serialized.FindProperty("areaCulling").objectReferenceValue = culling;
        serialized.FindProperty("head").objectReferenceValue = rig.Camera.transform;
        serialized.FindProperty("mapRoot").objectReferenceValue = canvasRect.gameObject;
        serialized.FindProperty("mapPivot").objectReferenceValue = mapPivot;
        serialized.FindProperty("northPivot").objectReferenceValue = northPivot;
        serialized.FindProperty("playerArrow").objectReferenceValue = playerArrow.rectTransform;
        serialized.FindProperty("radarRadius").floatValue = RADAR_RADIUS;
        SetArea(serialized, "groundsArea", groundsContent, groundsMap.Center, GROUNDS_VIEW_RADIUS);
        SetArea(serialized, "templeArea", templeContent, templeMap.Center, TEMPLE_VIEW_RADIUS);
        serialized.ApplyModifiedProperties();

        // Tat san: nut Y moi hien
        canvasRect.gameObject.SetActive(false);
        return panel;
    }

    // Cham co kich thuoc co dinh tren man hinh: doi ra met theo ti le phong cua khu (MapPivot nhan RADAR_RADIUS / viewRadius)
    private static RectTransform CreateAreaContent(string objectName, RectTransform parent, AreaMap area, Sprite circle, float viewRadius)
    {
        RectTransform content = CreateRect(objectName, parent, Vector2.one * area.Size);
        RawImage image = content.gameObject.AddComponent<RawImage>();
        image.texture = area.Texture;
        image.raycastTarget = false;

        float dotMeters = DOT_SIZE * viewRadius / RADAR_RADIUS;
        foreach (Vector3 pad in area.Pads)
        {
            CreateDot(content, circle, area.Center, pad, dotMeters);
        }

        foreach (Vector3 portal in area.Portals)
        {
            CreateDot(content, circle, area.Center, portal, dotMeters * PORTAL_DOT_SCALE);
        }

        return content;
    }

    private static void CreateDot(RectTransform content, Sprite circle, Vector2 center, Vector3 worldPosition, float size)
    {
        Image dot = CreateImage("Dot", content, circle, DOT_COLOR, Vector2.one * size);
        dot.rectTransform.anchoredPosition = new Vector2(worldPosition.x - center.x, worldPosition.z - center.y);
    }

    private static void SetArea(SerializedObject panel, string areaProperty, RectTransform content, Vector2 center, float viewRadius)
    {
        panel.FindProperty(areaProperty + ".content").objectReferenceValue = content;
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

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(TEXTURE_FOLDER))
        {
            AssetDatabase.CreateFolder(TEXTURE_FOLDER_PARENT, TEXTURE_FOLDER_NAME);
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
        importer.maxTextureSize = maxSize;
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.SaveAndReimport();
    }
}
