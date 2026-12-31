using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Dung lo trinh tham quan: cac khu (TourZone), bang ten khu (TourBanner) va dat khach xuat phat o TP_007. Chay trong menu Setup Visitor Guide.
// Chia khu do nguoi dung dat (21/12/2026): TP_012 san cho, TP_027 sanh chinh, den chinh, TP_068 lang mo, TP_082 nha ve sinh.
// 23/12/2026: doi tu bang be -> khu sang o khu vuc dat trong scene, buoc vao o nao thi hien ten khu do (kieu GTA).
// Root TourZones da co thi giu nguyen (khu nguoi dung da keo / doi ten khong mat). Muon ve ranh mac dinh: xoa root do roi chay lai menu
public static class TourGuideBuilder
{
    private const string ROOT_NAME = "TourGuide";
    private const string UNDO_NAME = "Build Tour Guide";
    private const string LAYER_UI = "UI";
    private const string TELEPORT_ROOT_NAME = "TeleportPoints";
    private const string ZONES_ROOT_NAME = "TourZones";

    private const string START_PAD = "TP_007";
    // Khach mo mat ra la nhin ve cong sanh chinh (khu tiep theo)
    private const string START_FACING_PAD = "TP_027";
    // Cuoi khu lang mo: xem het cac khu va da toi day thi hien loi ket
    private const string END_PAD = "TP_120";

    private const string TITLE_COURTYARD = "Sân chờ của đền";
    private const string TITLE_HALL = "Sảnh chính";
    private const string TITLE_TEMPLE = "Đền chính";
    private const string TITLE_TOMBS = "Khu lăng mộ";
    private const string TITLE_RESTROOM = "Khu nhà vệ sinh";
    private const string TITLE_OUTSIDE = "Lối ra ngoài đền";

    // Khu den nam xoay so voi truc the gioi: o khu xoay theo cho khop tuong rao
    private const float GROUNDS_YAW = -11.5f;
    // Goc cua bang GROUNDS_ZONES (toa do trong model DENMAU): giua khuon vien
    private static readonly Vector3 GROUNDS_ORIGIN = new Vector3(-22.77f, 0f, -62.91f);

    // min x, min z, max x, max z (m) tinh tu GROUNDS_ORIGIN, da xoay theo khu den.
    // Nhieu o cung ten la 1 khu. 2 o khac khu de len nhau thi o dung truoc duoc tinh (nha ve sinh, lang mo an vao goc o sanh chinh)
    private static readonly ZoneSpec[] GROUNDS_ZONES =
    {
        // Khong tinh vao tien do: khong bat khach vao nha ve sinh moi duoc tinh la xem het
        new ZoneSpec("Zone_NhaVeSinh", TITLE_RESTROOM, new Vector4(-19f, -24.5f, -7.2f, -6.3f), false),
        // Loi vuon ben phai den chinh, roi phan dat phia sau
        new ZoneSpec("Zone_LangMo", TITLE_TOMBS, new Vector4(5f, -34f, 14.4f, -6.3f), true),
        // Cho hep canh nha phu phai, nen vuon chu khong con gach san
        new ZoneSpec("Zone_LangMo_LoiVao", TITLE_TOMBS, new Vector4(12f, -6.3f, 14.4f, -1f), true),
        new ZoneSpec("Zone_LangMo_PhiaSau", TITLE_TOMBS, new Vector4(-20.5f, -34f, 5f, -26f), true),
        new ZoneSpec("Zone_SanhChinh", TITLE_HALL, new Vector4(-9f, -11.8f, 14.4f, 13.4f), true),
        // Khong tinh vao tien do: khach xuat phat trong san, loi nay chi de ra ve
        new ZoneSpec("Zone_LoiRaNgoai", TITLE_OUTSIDE, new Vector4(14.5f, -47.5f, 21f, 14.4f), false),
        // Khoang trong ngoai tuong san cho, truoc khi vao duong
        new ZoneSpec("Zone_LoiRaNgoai_DauDuong", TITLE_OUTSIDE, new Vector4(16.9f, 14.4f, 22.5f, 18.4f), false),
        new ZoneSpec("Zone_SanCho", TITLE_COURTYARD, new Vector4(-4.5f, 14.4f, 22.5f, 38.5f), true),
    };

    // Ca noi that den chinh (toa do trong model noi that)
    private static readonly ZoneSpec TEMPLE_ZONE = new ZoneSpec("Zone_DenChinh", TITLE_TEMPLE, new Vector4(-7f, -11f, 7f, 2f), true);

    // Cung kieu bang huong dan (VrUiStyle), thap hon vi khong co nut. 1 px = 1 mm
    private const float CANVAS_SCALE = 0.001f;
    private const float CONTENT_WIDTH = 680f;
    private const float PROGRESS_TEXT_X = -230f;
    private const float PROGRESS_BAR_X = 115f;
    private const float HEADER_Y = 82f;
    private const float PROGRESS_RADIUS = 4f;
    private const float TITLE_Y = 28f;
    private const float HINT_Y = -54f;
    private const float PROGRESS_FONT = 24f;
    private const float TITLE_FONT = 44f;
    private const float HINT_FONT = 28f;
    private const float HINT_FONT_MIN = 22f;
    private const float ZONE_FONT = 60f;
    private const float ZONE_FONT_MIN = 40f;
    private const float ZONE_LINE_Y = -44f;
    private static readonly Vector2 PANEL_SIZE = new Vector2(760f, 236f);
    private static readonly Vector2 PROGRESS_TEXT_SIZE = new Vector2(220f, 32f);
    private static readonly Vector2 PROGRESS_BAR_SIZE = new Vector2(450f, 8f);
    private static readonly Vector2 TITLE_SIZE = new Vector2(CONTENT_WIDTH, 58f);
    private static readonly Vector2 HINT_SIZE = new Vector2(CONTENT_WIDTH, 88f);
    private static readonly Vector2 ZONE_PANEL_SIZE = new Vector2(700f, 140f);
    private static readonly Vector2 ZONE_TEXT_SIZE = new Vector2(620f, 80f);
    private static readonly Vector2 ZONE_LINE_SIZE = new Vector2(160f, 6f);

    private readonly struct ZoneSpec
    {
        public readonly string ObjectName;
        public readonly string Title;
        public readonly Vector4 Limits;
        public readonly bool IsCounted;

        public ZoneSpec(string objectName, string title, Vector4 limits, bool isCounted)
        {
            ObjectName = objectName;
            Title = title;
            Limits = limits;
            IsCounted = isCounted;
        }
    }

    public static TourGuide Build(Scene scene, XROrigin rig, VrMenuPanel menuPanel, TutorialPanel tutorial, TMP_Text menuProgressText, out string report)
    {
        TempleAreaCulling culling = TempleTourSetupMenu.FindInScene<TempleAreaCulling>(scene);
        Transform padGroup = FindPadGroup(scene);
        GameObject grounds = TempleTourSetupMenu.FindGrounds(scene);
        GameObject temple = TempleTourSetupMenu.FindTemple(scene);
        if (culling == null || padGroup == null || grounds == null || temple == null)
        {
            report = $"skipped, needed: TempleAreaCulling, both models and {TELEPORT_ROOT_NAME}/{TempleTourSetupMenu.GROUNDS_PADS_GROUP}.";
            return null;
        }

        Transform startPad = padGroup.Find(START_PAD);
        if (startPad == null)
        {
            report = $"skipped, start pad {START_PAD} not found under {TELEPORT_ROOT_NAME}/{TempleTourSetupMenu.GROUNDS_PADS_GROUP}.";
            return null;
        }

        TourZone[] zones = LoadOrCreateZones(scene, grounds.transform, temple.transform, out string zoneReport);
        GameObject oldRoot = TempleTourSetupMenu.FindRoot(scene, ROOT_NAME);
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot);
        }

        GameObject root = new GameObject(ROOT_NAME);
        SceneManager.MoveGameObjectToScene(root, scene);
        TourBanner banner = CreateBanner(root.transform, rig, menuPanel, tutorial);

        TourGuide guide = root.AddComponent<TourGuide>();
        Transform endPad = padGroup.Find(END_PAD);
        SerializedObject serialized = new SerializedObject(guide);
        serialized.FindProperty("areaCulling").objectReferenceValue = culling;
        serialized.FindProperty("head").objectReferenceValue = rig.Camera.transform;
        serialized.FindProperty("banner").objectReferenceValue = banner;
        serialized.FindProperty("menuProgressText").objectReferenceValue = menuProgressText;
        serialized.FindProperty("endPad").objectReferenceValue = endPad;
        AmbienceSetupMenu.AssignArray(serialized, "zones", zones);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);

        report = $"{zoneReport}, start at {START_PAD}. {PlaceRigAtStart(rig, startPad, padGroup.Find(START_FACING_PAD))}";
        if (endPad == null)
        {
            report += $" End pad {END_PAD} not found: the closing message will not show.";
        }

        return guide;
    }

    private static TourZone[] LoadOrCreateZones(Scene scene, Transform grounds, Transform temple, out string report)
    {
        GameObject root = TempleTourSetupMenu.FindRoot(scene, ZONES_ROOT_NAME);
        TourZone[] zones = root != null ? root.GetComponentsInChildren<TourZone>() : System.Array.Empty<TourZone>();
        if (zones.Length > 0)
        {
            report = $"{zones.Length} zones kept from root {ZONES_ROOT_NAME}";
            return zones;
        }

        if (root == null)
        {
            root = new GameObject(ZONES_ROOT_NAME);
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        }

        List<TourZone> created = new List<TourZone>();
        Vector3 groundsOrigin = grounds.TransformPoint(GROUNDS_ORIGIN);
        Quaternion groundsRotation = grounds.rotation * Quaternion.Euler(0f, GROUNDS_YAW, 0f);
        foreach (ZoneSpec spec in GROUNDS_ZONES)
        {
            created.Add(CreateZone(root.transform, groundsOrigin, groundsRotation, spec, false));
        }

        created.Add(CreateZone(root.transform, temple.position, temple.rotation, TEMPLE_ZONE, true));
        report = $"{created.Count} zones created under root {ZONES_ROOT_NAME}";
        return created.ToArray();
    }

    private static TourZone CreateZone(Transform parent, Vector3 origin, Quaternion rotation, ZoneSpec spec, bool isInTemple)
    {
        Vector4 limits = spec.Limits;
        GameObject zoneObject = new GameObject(spec.ObjectName);
        zoneObject.transform.SetParent(parent, false);
        zoneObject.transform.SetPositionAndRotation(
            origin + rotation * new Vector3((limits.x + limits.z) * 0.5f, 0f, (limits.y + limits.w) * 0.5f), rotation);
        TourZone zone = zoneObject.AddComponent<TourZone>();
        SerializedObject serialized = new SerializedObject(zone);
        serialized.FindProperty("title").stringValue = spec.Title;
        serialized.FindProperty("size").vector2Value = new Vector2(limits.z - limits.x, limits.w - limits.y);
        serialized.FindProperty("isInTemple").boolValue = isInTemple;
        serialized.FindProperty("isCounted").boolValue = spec.IsCounted;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        Undo.RegisterCreatedObjectUndo(zoneObject, UNDO_NAME);
        return zone;
    }

    private static Transform FindPadGroup(Scene scene)
    {
        GameObject teleportRoot = TempleTourSetupMenu.FindRoot(scene, TELEPORT_ROOT_NAME);
        return teleportRoot != null ? teleportRoot.transform.Find(TempleTourSetupMenu.GROUNDS_PADS_GROUP) : null;
    }

    private static string PlaceRigAtStart(XROrigin rig, Transform startPad, Transform facingPad)
    {
        Transform rigTransform = rig.transform;
        Quaternion rotation = rigTransform.rotation;
        if (facingPad != null)
        {
            Vector3 forward = Vector3.ProjectOnPlane(facingPad.position - startPad.position, Vector3.up);
            if (forward.sqrMagnitude > Mathf.Epsilon)
            {
                rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
        }

        Undo.RecordObject(rigTransform, UNDO_NAME);
        rigTransform.SetPositionAndRotation(startPad.position, rotation);
        PrefabUtility.RecordPrefabInstancePropertyModifications(rigTransform);
        return $"XR rig moved to {startPad.name}, facing {(facingPad != null ? facingPad.name : "forward")}.";
    }

    private static TourBanner CreateBanner(Transform parent, XROrigin rig, VrMenuPanel menuPanel, TutorialPanel tutorial)
    {
        GameObject holder = new GameObject("Banner");
        holder.transform.SetParent(parent, false);
        TourBanner banner = holder.AddComponent<TourBanner>();

        // Khong co raycaster: tia tay cam xuyen qua bang, khong can duong bam bien / ngam be
        GameObject canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvasObject.transform.SetParent(holder.transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = rig.Camera;
        RectTransform rect = canvasObject.GetComponent<RectTransform>();
        rect.sizeDelta = PANEL_SIZE;
        rect.localScale = Vector3.one * CANVAS_SCALE;

        RectTransform zoneGroup = CreateGroup("ZoneName", rect);
        VrUiStyle.CreateFrame(zoneGroup, ZONE_PANEL_SIZE);
        VrUiStyle.CreateImage("Background", zoneGroup, Vector2.zero, ZONE_PANEL_SIZE, VrUiStyle.PANEL, VrUiStyle.PANEL_RADIUS);
        TMP_Text zoneText = VrUiStyle.CreateText("Title", zoneGroup, Vector2.zero, ZONE_TEXT_SIZE,
            ZONE_FONT, VrUiStyle.TITLE, FontStyles.Bold, TextAlignmentOptions.Center);
        VrUiStyle.SetAutoSize(zoneText, ZONE_FONT_MIN, ZONE_FONT);
        VrUiStyle.CreateImage("Line", zoneGroup, new Vector2(0f, ZONE_LINE_Y), ZONE_LINE_SIZE, VrUiStyle.GOLD, ZONE_LINE_SIZE.y * 0.5f);

        RectTransform finalGroup = CreateGroup("FinalMessage", rect);
        VrUiStyle.CreateFrame(finalGroup, PANEL_SIZE);
        VrUiStyle.CreateImage("Background", finalGroup, Vector2.zero, PANEL_SIZE, VrUiStyle.PANEL, VrUiStyle.PANEL_RADIUS);
        TMP_Text progressText = VrUiStyle.CreateText("Progress", finalGroup, new Vector2(PROGRESS_TEXT_X, HEADER_Y), PROGRESS_TEXT_SIZE,
            PROGRESS_FONT, VrUiStyle.TEXT_DIM, FontStyles.Normal, TextAlignmentOptions.Left);
        // Loi ket chi hien khi da xem het: thanh tien do luon day
        VrUiStyle.CreateImage("ProgressBar", finalGroup, new Vector2(PROGRESS_BAR_X, HEADER_Y), PROGRESS_BAR_SIZE, VrUiStyle.GOLD, PROGRESS_RADIUS);
        TMP_Text titleText = VrUiStyle.CreateText("Title", finalGroup, new Vector2(0f, TITLE_Y), TITLE_SIZE,
            TITLE_FONT, VrUiStyle.TITLE, FontStyles.Bold, TextAlignmentOptions.Left);
        TMP_Text hintText = VrUiStyle.CreateText("Hint", finalGroup, new Vector2(0f, HINT_Y), HINT_SIZE,
            HINT_FONT, VrUiStyle.TEXT, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        VrUiStyle.SetAutoSize(hintText, HINT_FONT_MIN, HINT_FONT);
        VrUiStyle.ShowOnTop(canvasObject);

        SerializedObject serialized = new SerializedObject(banner);
        serialized.FindProperty("head").objectReferenceValue = rig.Camera.transform;
        serialized.FindProperty("menuPanel").objectReferenceValue = menuPanel;
        serialized.FindProperty("tutorial").objectReferenceValue = tutorial;
        serialized.FindProperty("panelRoot").objectReferenceValue = canvasObject;
        serialized.FindProperty("canvasGroup").objectReferenceValue = canvasObject.GetComponent<CanvasGroup>();
        serialized.FindProperty("zoneGroup").objectReferenceValue = zoneGroup.gameObject;
        serialized.FindProperty("zoneText").objectReferenceValue = zoneText;
        serialized.FindProperty("finalGroup").objectReferenceValue = finalGroup.gameObject;
        serialized.FindProperty("progressText").objectReferenceValue = progressText;
        serialized.FindProperty("titleText").objectReferenceValue = titleText;
        serialized.FindProperty("hintText").objectReferenceValue = hintText;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        int uiLayer = LayerMask.NameToLayer(LAYER_UI);
        foreach (Transform child in holder.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = uiLayer;
        }

        canvasObject.SetActive(false);
        return banner;
    }

    private static RectTransform CreateGroup(string objectName, RectTransform parent)
    {
        RectTransform group = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
        group.SetParent(parent, false);
        return group;
    }
}
