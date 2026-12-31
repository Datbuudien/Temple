using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// 1 lan bam cho phan danh cho khach tham quan: bien cong dang nut bam, 2 bien chi duong canh bien vao den, thuyet minh bat / tat tu menu A,
// bang huong dan luc moi vao app, nut "Huong dan" trong menu, chu thich nut tay cam (den pin = co trai), lo trinh tham quan (TourGuide),
// rung + tieng khi bam. Chu hien thi tieng Viet (nguoi dung yeu cau).
// Chay lai an toan: Narration / Tutorial / DirectionSigns / TourGuide / InteractionFeedback dung lai tu dau (rig ve cho xuat phat, TourZones giu nguyen),
// menu A chi them nut va xep lai cho
public static class VisitorGuideMenu
{
    public const string DIRECTION_SIGNS_ROOT_NAME = "DirectionSigns";

    private const string MENU_SETUP = "Tools/DenMau/Setup Visitor Guide";
    private const string DIALOG_TITLE = "Setup Visitor Guide";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[VisitorGuide]";
    private const string UNDO_NAME = "Setup Visitor Guide";

    private const string NARRATION_ROOT_NAME = "Narration";
    private const string FOCUS_PAUSE_ROOT_NAME = "FocusPause";
    private const string NARRATION_CLIP_PATH = "Assets/_Denmau/Audio/den_mau_thuyetminh.mp3";
    // File dai vai phut: Streaming khong nap ca file vao RAM, mono vi phat 2D
    private const float NARRATION_QUALITY = 0.7f;

    // Chu do nguoi dung dat (18/12/2026). Mui ten chi huong di, nhin tu phia khach dung doc bien
    private const string LABEL_TOMBS = "← Lối đi ra khu lăng mộ";
    private const string LABEL_RESTROOM = "Lối ra nhà WC →";
    private const string TOMBS_SIGN_NAME = "Sign_ToTombs";
    private const string RESTROOM_SIGN_NAME = "Sign_ToRestroom";
    // Bien phu nho hon bien vao den (bien chinh, bam duoc)
    private const float DIRECTION_FONT_SCALE = 0.8f;
    private const float DIRECTION_SIGN_GAP = 0.6f;
    private const float DIRECTION_SIGN_PADDING = 0.1f;
    private const string FALLBACK_ENTER_TEXT = "Lối vào điện chính";
    private const string FALLBACK_EXIT_TEXT = "Quay trở lại ngoài sân";
    // Do dai tia tay cam (m): du xa de bam bien cong tu giua san
    private const float POINTER_REACH = 25f;

    private const string AUDIO_GUIDE_BUTTON_NAME = "AudioGuide";
    private const string HOW_TO_USE_BUTTON_NAME = "HowToUse";
    private const string TEXT_AUDIO_GUIDE = "Nghe thuyết minh";
    private const string TEXT_HOW_TO_USE = "Hướng dẫn";
    private const string TEXT_MORNING = "Buổi sáng";
    private const string TEXT_EVENING = "Buổi tối";
    private const string TEXT_QUIT = "Thoát";
    private const string MENU_BACKGROUND_NAME = "Background";
    private const string LAYER_UI = "UI";
    private const string MENU_FRAME_NAME = "Frame";
    private const string MENU_TITLE_NAME = "Title";
    private const string MENU_HINT_NAME = "CloseHint";
    private const string MENU_LINE_NAME = "Line";
    private const string TEXT_MENU_TITLE = "Menu";
    private const string TEXT_MENU_HINT = "Bấm A để đóng";
    private const float MENU_HEADER_X = 120f;
    private const float MENU_HEADER_Y = 246f;
    private const string MENU_PROGRESS_NAME = "TourProgress";
    private const float MENU_PROGRESS_Y = 204f;
    private const float MENU_PROGRESS_FONT = 24f;
    private const float MENU_TITLE_FONT = 36f;
    private const float MENU_HINT_FONT = 22f;
    private const float MENU_LINE_Y = -128f;
    private const float MENU_LINE_RADIUS = 1f;
    private const float MENU_FONT_MIN = 26f;
    private const float MENU_FONT_MAX = 34f;

    private const string QUIT_CONFIRM_NAME = "QuitConfirm";
    private const string TEXT_QUIT_TITLE = "Thoát ứng dụng?";
    private const string TEXT_QUIT_BODY = "Bạn có chắc muốn kết thúc buổi tham quan không?";
    private const string TEXT_QUIT_CANCEL = "Ở lại tham quan";
    private const string TEXT_QUIT_CONFIRM = "Thoát";
    private const float QUIT_TITLE_FONT = 42f;
    private const float QUIT_BODY_FONT = 30f;

    // 2 buoi la 1 cap lua chon nen dung canh nhau; Thoat nam duoi duong ke, cach xa: tranh bam nham thoat app
    private static readonly Vector2 MENU_SIZE = new Vector2(540f, 584f);
    private static readonly Vector2 MENU_HEADER_SIZE = new Vector2(220f, 44f);
    private static readonly Vector2 MENU_LINE_SIZE = new Vector2(460f, 2f);
    private static readonly Vector2 HALF_BUTTON_SIZE = new Vector2(222f, 84f);
    private static readonly Vector2 WIDE_BUTTON_SIZE = new Vector2(460f, 84f);
    private static readonly Vector2 MENU_PROGRESS_SIZE = new Vector2(460f, 32f);
    private static readonly Vector2 MORNING_POSITION = new Vector2(-119f, 134f);
    private static readonly Vector2 EVENING_POSITION = new Vector2(119f, 134f);
    private static readonly Vector2 AUDIO_GUIDE_POSITION = new Vector2(0f, 34f);
    private static readonly Vector2 HOW_TO_USE_POSITION = new Vector2(0f, -66f);
    private static readonly Vector2 QUIT_POSITION = new Vector2(0f, -194f);
    private static readonly Vector2 QUIT_TITLE_POSITION = new Vector2(0f, 170f);
    private static readonly Vector2 QUIT_TITLE_SIZE = new Vector2(460f, 60f);
    private static readonly Vector2 QUIT_BODY_POSITION = new Vector2(0f, 82f);
    private static readonly Vector2 QUIT_BODY_SIZE = new Vector2(460f, 100f);
    // Nut "O lai" nam dung cho nut Thoat vua bam: lo tay bam 2 lan thi van o lai trong app
    private static readonly Vector2 QUIT_CONFIRM_POSITION = new Vector2(0f, -66f);

    // Trang am: phan biet voi bien xanh bam chon duoc, bien nay chi de doc
    private static readonly Color DIRECTION_COLOR = new Color(1f, 0.93f, 0.75f, 1f);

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

    public static string Setup(Scene scene)
    {
        XROrigin rig = TempleTourSetupMenu.FindInScene<XROrigin>(scene);
        InputReader inputReader = TempleTourSetupMenu.FindInScene<InputReader>(scene);
        VrMenuPanel menuPanel = TempleTourSetupMenu.FindInScene<VrMenuPanel>(scene);
        TeleportationProvider provider = TempleTourSetupMenu.FindInScene<TeleportationProvider>(scene);
        if (rig == null || rig.Camera == null || inputReader == null || menuPanel == null || provider == null)
        {
            return "Nothing changed. Open the VrMain scene and run Setup Temple Tour first.";
        }

        Undo.SetCurrentGroupName(UNDO_NAME);
        int undoGroup = Undo.GetCurrentGroup();
        StringBuilder report = new StringBuilder();
        TemplePortalSign enterSign = ConvertPortalSign(scene, rig, provider, TempleTourSetupMenu.GROUNDS_PORTAL_NAME, TempleTourSetupMenu.TEMPLE_ENDPOINT_NAME);
        TemplePortalSign exitSign = ConvertPortalSign(scene, rig, provider, TempleTourSetupMenu.TEMPLE_PORTAL_NAME, TempleTourSetupMenu.GROUNDS_ENDPOINT_NAME);
        report.AppendLine($"Portal signs: {AssignPortalsToAreaCulling(scene, enterSign, exitSign)} {ExtendPointerReach(rig)}");
        report.AppendLine($"Direction signs: {BuildDirectionSigns(scene, enterSign)}");

        NarrationPlayer narration = BuildNarration(scene, out string narrationReport);
        report.AppendLine($"Audio guide: {narrationReport}");

        TutorialPanel tutorial = TutorialBuilder.Build(scene, rig, inputReader, menuPanel, provider,
            GetLabel(enterSign, FALLBACK_ENTER_TEXT), GetLabel(exitSign, FALLBACK_EXIT_TEXT));
        report.AppendLine("Tutorial: built, shows when the app starts.");
        report.AppendLine($"Audio guide auto-play: {LinkNarrationToTutorial(narration, tutorial)}");
        report.AppendLine($"Menu (A): {AddMenuButtons(menuPanel, narration, tutorial, out TMP_Text menuProgressText)}");
        report.AppendLine($"Controller hints: {ControllerHintBuilder.Build(rig, menuPanel)}");
        TourGuide tourGuide = TourGuideBuilder.Build(scene, rig, menuPanel, tutorial, menuProgressText, out string tourReport);
        report.AppendLine($"Tour route: {tourReport}");
        report.AppendLine($"Meta button: {BuildFocusPause(scene)}");
        // Sau cung: gom moi nut vua dung o tren
        report.AppendLine($"Feedback: {InteractionFeedbackBuilder.Build(scene, rig, inputReader, provider, tourGuide, narration)}");

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"{LOG_PREFIX} {report}");
        return report.ToString();
    }

    // Doi bien cong cu (diem teleport, chu 3D) sang bien dang nut, giu nguyen cho dat, huong, chu va co chu nguoi dung da chinh.
    // Bien da la dang nut thi dung lai y nhu vay (chay lai menu an toan)
    private static TemplePortalSign ConvertPortalSign(Scene scene, XROrigin rig, TeleportationProvider provider, string portalName, string endpointName)
    {
        GameObject portals = TempleTourSetupMenu.FindRoot(scene, TempleTourSetupMenu.PORTALS_ROOT_NAME);
        Transform oldSign = portals != null ? portals.transform.Find(portalName) : null;
        TMP_Text oldText = oldSign != null ? oldSign.GetComponentInChildren<TMP_Text>(true) : null;
        if (oldText == null)
        {
            return null;
        }

        TemplePortalSign oldPortal = oldSign.GetComponent<TemplePortalSign>();
        Transform destination = oldPortal != null ? oldPortal.Destination : portals.transform.Find(endpointName);
        if (destination == null)
        {
            return null;
        }

        string label = oldText.text;
        float worldFontSize = PortalSignBuilder.GetWorldFontSize(oldText);
        Vector3 position = oldSign.position;
        Quaternion rotation = oldSign.rotation;
        int siblingIndex = oldSign.GetSiblingIndex();
        Undo.DestroyObjectImmediate(oldSign.gameObject);

        TemplePortalSign sign = PortalSignBuilder.Create(portals.transform, portalName, label, worldFontSize, position, rotation,
            destination, provider, rig.Camera);
        sign.transform.SetSiblingIndex(siblingIndex);
        Undo.RegisterCreatedObjectUndo(sign.gameObject, UNDO_NAME);
        return sign;
    }

    private static string AssignPortalsToAreaCulling(Scene scene, TemplePortalSign enterSign, TemplePortalSign exitSign)
    {
        if (enterSign == null || exitSign == null)
        {
            return $"NOT converted: {TempleTourSetupMenu.PORTALS_ROOT_NAME}/{TempleTourSetupMenu.GROUNDS_PORTAL_NAME} or "
                + $"{TempleTourSetupMenu.TEMPLE_PORTAL_NAME} (or their endpoints) not found. Run Rebuild Temple Portals, then this menu again.";
        }

        TempleAreaCulling culling = TempleTourSetupMenu.FindInScene<TempleAreaCulling>(scene);
        if (culling == null)
        {
            return "converted to buttons, but TempleAreaCulling was not found: run Apply Quest Optimizations.";
        }

        SerializedObject serialized = new SerializedObject(culling);
        AmbienceSetupMenu.AssignArray(serialized, "portalsIntoTemple", new[] { enterSign });
        AmbienceSetupMenu.AssignArray(serialized, "portalsToGrounds", new[] { exitSign });
        // 2 model chong toa do: bien cua khu kia van nam trong tam tia, phai tat theo khu de khong bam nham
        AddToObjectList(serialized.FindProperty("groundsObjects"), enterSign.gameObject);
        AddToObjectList(serialized.FindProperty("templeObjects"), exitSign.gameObject);
        serialized.ApplyModifiedProperties();
        return "both signs are buttons now (point a controller at the sign, pull the trigger).";
    }

    // Tia UI cua tay cam mac dinh chi dai 10 m: khach phai bam duoc bien cong tu xa
    private static string ExtendPointerReach(XROrigin rig)
    {
        int count = 0;
        foreach (CurveInteractionCaster caster in rig.GetComponentsInChildren<CurveInteractionCaster>(true))
        {
            if (caster.castDistance >= POINTER_REACH)
            {
                continue;
            }

            Undo.RecordObject(caster, UNDO_NAME);
            caster.castDistance = POINTER_REACH;
            PrefabUtility.RecordPrefabInstancePropertyModifications(caster);
            count++;
        }

        return count > 0 ? $"Controller pointer reach set to {POINTER_REACH} m on {count} hand(s)." : string.Empty;
    }

    private static string GetLabel(TemplePortalSign sign, string fallback)
    {
        TMP_Text text = sign != null ? sign.GetComponentInChildren<TMP_Text>(true) : null;
        return text != null ? text.text : fallback;
    }

    // Dat theo bien vao den hien co trong scene (nguoi dung co the da keo bien) de 2 bien phu luon dung canh no
    private static string BuildDirectionSigns(Scene scene, TemplePortalSign enterSign)
    {
        TMP_Text enterText = enterSign != null ? enterSign.GetComponentInChildren<TMP_Text>(true) : null;
        if (enterText == null)
        {
            return $"skipped, sign {TempleTourSetupMenu.GROUNDS_PORTAL_NAME} not found. Run Rebuild Temple Portals first.";
        }

        GameObject oldRoot = TempleTourSetupMenu.FindRoot(scene, DIRECTION_SIGNS_ROOT_NAME);
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot);
        }

        GameObject root = new GameObject(DIRECTION_SIGNS_ROOT_NAME);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);

        float enterHalfWidth = enterText.GetPreferredValues(enterText.text).x * enterText.transform.lossyScale.x * 0.5f;
        float worldFontSize = PortalSignBuilder.GetWorldFontSize(enterText) * DIRECTION_FONT_SCALE;
        // Nhin tu phia khach (mat truoc chu), ben trai = -X cua bien
        CreateDirectionSign(root.transform, enterSign.transform, enterText, TOMBS_SIGN_NAME, LABEL_TOMBS, -1f, enterHalfWidth, worldFontSize);
        CreateDirectionSign(root.transform, enterSign.transform, enterText, RESTROOM_SIGN_NAME, LABEL_RESTROOM, 1f, enterHalfWidth, worldFontSize);
        return $"2 signs beside {enterSign.name}, under root {DIRECTION_SIGNS_ROOT_NAME}. {RegisterWithAreaCulling(scene, root)}";
    }

    private static void CreateDirectionSign(Transform parent, Transform anchor, TMP_Text enterText, string objectName, string label,
        float side, float enterHalfWidth, float worldFontSize)
    {
        GameObject sign = new GameObject(objectName);
        sign.transform.SetParent(parent, false);
        TextMeshPro text = sign.AddComponent<TextMeshPro>();
        text.font = enterText.font;
        // Cung vat lieu vien toi voi bien vao den: nen trong suot van doc duoc tren tuong trang / troi
        text.fontSharedMaterial = enterText.fontSharedMaterial;
        text.fontSize = worldFontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = DIRECTION_COLOR;
        text.text = label;
        Vector2 size = text.GetPreferredValues(label);
        text.rectTransform.sizeDelta = size + Vector2.one * (DIRECTION_SIGN_PADDING * 2f);

        float offset = enterHalfWidth + DIRECTION_SIGN_GAP + size.x * 0.5f;
        sign.transform.SetPositionAndRotation(anchor.position + anchor.right * (side * offset), anchor.rotation);
    }

    // Bien o ngoai san: vao den thi tat cung khu ngoai. QuestOptimizationMenu cung co ten root nay nen chay lai van giu
    private static string RegisterWithAreaCulling(Scene scene, GameObject signs)
    {
        TempleAreaCulling culling = TempleTourSetupMenu.FindInScene<TempleAreaCulling>(scene);
        if (culling == null)
        {
            return "TempleAreaCulling not found: run Apply Quest Optimizations.";
        }

        SerializedObject serialized = new SerializedObject(culling);
        AddToObjectList(serialized.FindProperty("groundsObjects"), signs);
        serialized.ApplyModifiedProperties();
        return "Hidden inside the main temple.";
    }

    // Bo o trong (ban cu vua bi xoa khi dung lai) roi them neu chua co
    public static void AddToObjectList(SerializedProperty list, Object item)
    {
        for (int i = list.arraySize - 1; i >= 0; i--)
        {
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == null)
            {
                list.DeleteArrayElementAtIndex(i);
            }
        }

        for (int i = 0; i < list.arraySize; i++)
        {
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == item)
            {
                return;
            }
        }

        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
    }

    private static NarrationPlayer BuildNarration(Scene scene, out string report)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(NARRATION_CLIP_PATH);
        if (clip == null)
        {
            report = $"skipped, clip not found at {NARRATION_CLIP_PATH}.";
            return null;
        }

        ConfigureNarrationImport();
        GameObject oldRoot = TempleTourSetupMenu.FindRoot(scene, NARRATION_ROOT_NAME);
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot);
        }

        GameObject root = new GameObject(NARRATION_ROOT_NAME);
        SceneManager.MoveGameObjectToScene(root, scene);
        AudioSource source = root.AddComponent<AudioSource>();
        source.clip = clip;
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        // Uu tien cao nhat: khong bi nguon moi truong gianh kenh
        source.priority = 0;
        NarrationPlayer player = root.AddComponent<NarrationPlayer>();

        List<AudioSource> ambient = new List<AudioSource>();
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            foreach (AudioSource other in sceneRoot.GetComponentsInChildren<AudioSource>(true))
            {
                // Tieng bam nut khong phai am thanh moi truong: dang thuyet minh van phai nghe thay
                if (other != source && other.GetComponent<InteractionFeedback>() == null)
                {
                    ambient.Add(other);
                }
            }
        }

        SerializedObject serialized = new SerializedObject(player);
        serialized.FindProperty("narrationSource").objectReferenceValue = source;
        SerializedProperty list = serialized.FindProperty("ambientSources");
        list.arraySize = ambient.Count;
        for (int i = 0; i < ambient.Count; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = ambient[i];
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        report = $"{clip.name}, mutes {ambient.Count} ambient sounds while playing. Play / stop from the menu (A).";
        return player;
    }

    // Thuyet minh dung truoc bang huong dan (bang huong dan can biet nut menu): noi 2 ben sau khi ca 2 da co
    private static string LinkNarrationToTutorial(NarrationPlayer narration, TutorialPanel tutorial)
    {
        if (narration == null || tutorial == null)
        {
            return "skipped, narration or tutorial was not built.";
        }

        SerializedObject serialized = new SerializedObject(narration);
        serialized.FindProperty("tutorial").objectReferenceValue = tutorial;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return "plays once when the visitor finishes or skips the tutorial.";
    }

    // Meta yeu cau app tam dung khi mat focus (nut Meta, thao kinh). Root rieng: khong thuoc khu nao nen khong bi TempleAreaCulling tat
    private static string BuildFocusPause(Scene scene)
    {
        GameObject oldRoot = TempleTourSetupMenu.FindRoot(scene, FOCUS_PAUSE_ROOT_NAME);
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot);
        }

        GameObject root = new GameObject(FOCUS_PAUSE_ROOT_NAME);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.AddComponent<FocusPause>();
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        return $"root {FOCUS_PAUSE_ROOT_NAME}: pressing the Meta button pauses time and sound until the app has focus again.";
    }

    private static void ConfigureNarrationImport()
    {
        AudioImporter importer = AssetImporter.GetAtPath(NARRATION_CLIP_PATH) as AudioImporter;
        if (importer == null)
        {
            return;
        }

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        bool unchanged = settings.loadType == AudioClipLoadType.Streaming && settings.compressionFormat == AudioCompressionFormat.Vorbis
            && Mathf.Approximately(settings.quality, NARRATION_QUALITY) && importer.forceToMono;
        if (unchanged)
        {
            return;
        }

        settings.loadType = AudioClipLoadType.Streaming;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = NARRATION_QUALITY;
        importer.defaultSampleSettings = settings;
        importer.forceToMono = true;
        importer.SaveAndReimport();
    }

    // Khong dung lai VrMenu (InputReader nam tren do, nhieu thu tham chieu toi): chi them 2 nut va xep lai cho
    private static string AddMenuButtons(VrMenuPanel menuPanel, NarrationPlayer narration, TutorialPanel tutorial, out TMP_Text progressText)
    {
        progressText = null;
        SerializedObject serialized = new SerializedObject(menuPanel);
        GameObject menuRoot = serialized.FindProperty("menuRoot").objectReferenceValue as GameObject;
        Button morning = serialized.FindProperty("morningButton").objectReferenceValue as Button;
        Button evening = serialized.FindProperty("eveningButton").objectReferenceValue as Button;
        Button quit = serialized.FindProperty("quitButton").objectReferenceValue as Button;
        if (menuRoot == null || morning == null || evening == null || quit == null)
        {
            return "skipped, VrMenuPanel is missing its canvas or buttons.";
        }

        RectTransform canvas = (RectTransform)menuRoot.transform;
        progressText = StyleMenuPanel(canvas);
        StyleMenuButton(morning, TEXT_MORNING, MORNING_POSITION, HALF_BUTTON_SIZE);
        StyleMenuButton(evening, TEXT_EVENING, EVENING_POSITION, HALF_BUTTON_SIZE);
        StyleMenuButton(quit, TEXT_QUIT, QUIT_POSITION, WIDE_BUTTON_SIZE);
        ControllerHintBuilder.DestroyChild(canvas, AUDIO_GUIDE_BUTTON_NAME);
        ControllerHintBuilder.DestroyChild(canvas, HOW_TO_USE_BUTTON_NAME);

        Button audioGuide = null;
        TMP_Text audioGuideLabel = null;
        if (narration != null)
        {
            audioGuide = CreateMenuButton(canvas, AUDIO_GUIDE_BUTTON_NAME, TEXT_AUDIO_GUIDE, AUDIO_GUIDE_POSITION, out audioGuideLabel);
        }

        Button howToUse = CreateMenuButton(canvas, HOW_TO_USE_BUTTON_NAME, TEXT_HOW_TO_USE, HOW_TO_USE_POSITION, out TMP_Text _);
        // Tao cuoi cung: phu len tren moi nut cua menu
        GameObject quitConfirm = CreateQuitConfirm(canvas, out Button quitConfirmButton, out Button quitCancelButton);
        SetLayer(canvas);
        serialized.FindProperty("quitConfirmRoot").objectReferenceValue = quitConfirm;
        serialized.FindProperty("quitConfirmButton").objectReferenceValue = quitConfirmButton;
        serialized.FindProperty("quitCancelButton").objectReferenceValue = quitCancelButton;
        serialized.FindProperty("narrationButton").objectReferenceValue = audioGuide;
        serialized.FindProperty("narrationLabel").objectReferenceValue = audioGuideLabel;
        serialized.FindProperty("narration").objectReferenceValue = narration;
        serialized.FindProperty("tutorialButton").objectReferenceValue = howToUse;
        serialized.FindProperty("tutorial").objectReferenceValue = tutorial;
        // VrMenuPanel tu to mau nut luc chay theo cac o nay
        serialized.FindProperty("normalColor").colorValue = VrUiStyle.BUTTON;
        serialized.FindProperty("selectedColor").colorValue = VrUiStyle.BUTTON_SELECTED;
        serialized.FindProperty("hoverColor").colorValue = VrUiStyle.BUTTON_HOVER;
        serialized.FindProperty("pressedColor").colorValue = VrUiStyle.BUTTON_PRESSED;
        serialized.FindProperty("quitColor").colorValue = VrUiStyle.QUIT;
        serialized.FindProperty("quitHoverColor").colorValue = VrUiStyle.QUIT_HOVER;
        serialized.ApplyModifiedProperties();
        string audioNote = narration != null ? $"{TEXT_AUDIO_GUIDE}, " : string.Empty;
        return $"{TEXT_MORNING}, {TEXT_EVENING}, {audioNote}{TEXT_HOW_TO_USE}, {TEXT_QUIT} (asks first).";
    }

    // Bang hoi lai phu kin menu, nen dac chan tia: khong bam nham nut nam duoi. Nut "O lai" vang va to vi do la lua chon an toan
    private static GameObject CreateQuitConfirm(RectTransform canvas, out Button confirm, out Button cancel)
    {
        ControllerHintBuilder.DestroyChild(canvas, QUIT_CONFIRM_NAME);
        Image panel = VrUiStyle.CreateImage(QUIT_CONFIRM_NAME, canvas, Vector2.zero, MENU_SIZE, VrUiStyle.PANEL, VrUiStyle.PANEL_RADIUS);
        TMP_Text title = VrUiStyle.CreateText("Title", panel.rectTransform, QUIT_TITLE_POSITION, QUIT_TITLE_SIZE,
            QUIT_TITLE_FONT, VrUiStyle.TITLE, FontStyles.Bold, TextAlignmentOptions.Center);
        title.text = TEXT_QUIT_TITLE;
        TMP_Text body = VrUiStyle.CreateText("Body", panel.rectTransform, QUIT_BODY_POSITION, QUIT_BODY_SIZE,
            QUIT_BODY_FONT, VrUiStyle.TEXT, FontStyles.Normal, TextAlignmentOptions.Center);
        body.text = TEXT_QUIT_BODY;
        confirm = VrUiStyle.CreateButton("Confirm", TEXT_QUIT_CONFIRM, panel.rectTransform, QUIT_CONFIRM_POSITION, WIDE_BUTTON_SIZE,
            VrUiStyle.QUIT, VrUiStyle.QUIT_HOVER, VrUiStyle.BUTTON_PRESSED, VrUiStyle.TEXT, MENU_FONT_MAX, FontStyles.Normal, out TMP_Text _);
        cancel = VrUiStyle.CreateButton("Cancel", TEXT_QUIT_CANCEL, panel.rectTransform, QUIT_POSITION, WIDE_BUTTON_SIZE,
            VrUiStyle.GOLD, VrUiStyle.GOLD_HOVER, Color.white, VrUiStyle.TEXT_ON_GOLD, MENU_FONT_MAX, FontStyles.Bold, out TMP_Text _);
        panel.gameObject.SetActive(false);
        Undo.RegisterCreatedObjectUndo(panel.gameObject, UNDO_NAME);
        return panel.gameObject;
    }

    // Tra ve dong tien do tham quan (TourGuide ghi chu luc chay)
    private static TMP_Text StyleMenuPanel(RectTransform canvas)
    {
        Undo.RecordObject(canvas, UNDO_NAME);
        canvas.sizeDelta = MENU_SIZE;
        Transform background = canvas.Find(MENU_BACKGROUND_NAME);
        Image backgroundImage = background != null ? background.GetComponent<Image>() : null;
        if (backgroundImage != null)
        {
            Undo.RecordObject(backgroundImage.rectTransform, UNDO_NAME);
            backgroundImage.rectTransform.sizeDelta = MENU_SIZE;
            Undo.RecordObject(backgroundImage, UNDO_NAME);
            backgroundImage.color = VrUiStyle.PANEL;
            VrUiStyle.ApplyRounded(backgroundImage, VrUiStyle.PANEL_RADIUS);
        }

        ControllerHintBuilder.DestroyChild(canvas, MENU_FRAME_NAME);
        ControllerHintBuilder.DestroyChild(canvas, MENU_TITLE_NAME);
        ControllerHintBuilder.DestroyChild(canvas, MENU_HINT_NAME);
        ControllerHintBuilder.DestroyChild(canvas, MENU_LINE_NAME);
        ControllerHintBuilder.DestroyChild(canvas, MENU_PROGRESS_NAME);
        Undo.RegisterCreatedObjectUndo(VrUiStyle.CreateFrame(canvas, MENU_SIZE).gameObject, UNDO_NAME);

        TMP_Text title = VrUiStyle.CreateText(MENU_TITLE_NAME, canvas, new Vector2(-MENU_HEADER_X, MENU_HEADER_Y), MENU_HEADER_SIZE,
            MENU_TITLE_FONT, VrUiStyle.TITLE, FontStyles.Bold, TextAlignmentOptions.Left);
        title.text = TEXT_MENU_TITLE;
        Undo.RegisterCreatedObjectUndo(title.gameObject, UNDO_NAME);
        TMP_Text hint = VrUiStyle.CreateText(MENU_HINT_NAME, canvas, new Vector2(MENU_HEADER_X, MENU_HEADER_Y), MENU_HEADER_SIZE,
            MENU_HINT_FONT, VrUiStyle.TEXT_DIM, FontStyles.Normal, TextAlignmentOptions.Right);
        hint.text = TEXT_MENU_HINT;
        Undo.RegisterCreatedObjectUndo(hint.gameObject, UNDO_NAME);
        Image line = VrUiStyle.CreateImage(MENU_LINE_NAME, canvas, new Vector2(0f, MENU_LINE_Y), MENU_LINE_SIZE, VrUiStyle.BUTTON, MENU_LINE_RADIUS);
        line.raycastTarget = false;
        Undo.RegisterCreatedObjectUndo(line.gameObject, UNDO_NAME);

        TMP_Text progress = VrUiStyle.CreateText(MENU_PROGRESS_NAME, canvas, new Vector2(0f, MENU_PROGRESS_Y), MENU_PROGRESS_SIZE,
            MENU_PROGRESS_FONT, VrUiStyle.TEXT_DIM, FontStyles.Normal, TextAlignmentOptions.Left);
        progress.text = string.Empty;
        Undo.RegisterCreatedObjectUndo(progress.gameObject, UNDO_NAME);
        return progress;
    }

    // 3 nut co san cua VrMenu: giu nguyen object (VrMenuPanel dang tham chieu), chi doi cho, co, chu, kieu
    private static void StyleMenuButton(Button button, string label, Vector2 position, Vector2 size)
    {
        RectTransform rect = (RectTransform)button.transform;
        Undo.RecordObject(rect, UNDO_NAME);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        if (button.image != null)
        {
            Undo.RecordObject(button.image, UNDO_NAME);
            VrUiStyle.ApplyRounded(button.image, VrUiStyle.BUTTON_RADIUS);
        }

        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
        {
            return;
        }

        Undo.RecordObject(text, UNDO_NAME);
        text.text = label;
        StyleMenuLabel(text);
    }

    private static Button CreateMenuButton(RectTransform canvas, string objectName, string label, Vector2 position, out TMP_Text text)
    {
        Button button = VrUiStyle.CreateButton(objectName, label, canvas, position, WIDE_BUTTON_SIZE,
            VrUiStyle.BUTTON, VrUiStyle.BUTTON_HOVER, VrUiStyle.BUTTON_PRESSED, VrUiStyle.TEXT, MENU_FONT_MAX, FontStyles.Normal, out text);
        StyleMenuLabel(text);
        Undo.RegisterCreatedObjectUndo(button.gameObject, UNDO_NAME);
        return button;
    }

    private static void StyleMenuLabel(TMP_Text text)
    {
        text.color = VrUiStyle.TEXT;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        VrUiStyle.SetAutoSize(text, MENU_FONT_MIN, MENU_FONT_MAX);
    }

    private static void SetLayer(Transform root)
    {
        int uiLayer = LayerMask.NameToLayer(LAYER_UI);
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = uiLayer;
        }
    }
}
