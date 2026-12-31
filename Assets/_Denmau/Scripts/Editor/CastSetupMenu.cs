using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Management;

// Ban xem tren may tinh: kinh gui trang thai qua Wi-Fi, EXE tu ve lai canh (Scripts/Cast).
// Setup Cast dung lai object "Cast" tu dau va gan het tham chieu -> chay lai sau khi chay bat ky menu Setup / Build nao khac.
// APK va EXE phai build tu cung 1 scene, lech nhau thi EXE bao "Hai ban khong khop"
public static class CastSetupMenu
{
    private const string MENU_SETUP = "Tools/DenMau/Setup Cast";
    private const string MENU_BUILD = "Tools/DenMau/Build Cast Viewer (Windows)";
    private const string DIALOG_TITLE = "Cast";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[Cast]";
    private const string UNDO_NAME = "Setup Cast";

    private const string ROOT_NAME = "Cast";
    private const string SENDER_NAME = "Sender";
    private const string VIEWER_NAME = "Viewer";
    private const string LAYER_UI = "UI";
    private const string OUTPUT_PATH = "Builds/Windows/DenMau_Xem.exe";

    private const int STATUS_SORTING_ORDER = 100;
    private const float STATUS_BOTTOM_MARGIN = 60f;
    private const float STATUS_FONT = 30f;
    private static readonly Vector2 STATUS_REFERENCE = new Vector2(1920f, 1080f);
    private static readonly Vector2 STATUS_SIZE = new Vector2(980f, 150f);
    private static readonly Vector2 STATUS_TEXT_SIZE = new Vector2(920f, 126f);

    // Script cua XRI, OpenXR, Input System tren rig: tat het o ban xem. Script cua du an tren rig (minimap, chu thich, mo den) van chay
    private static readonly string[] HEADSET_NAMESPACES = { "UnityEngine.XR", "Unity.XR", "UnityEngine.InputSystem" };

    [MenuItem(MENU_SETUP)]
    private static void SetupFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Stop Play Mode first.", DIALOG_OK);
            return;
        }

        string report = Setup(SceneManager.GetActiveScene());
        Debug.Log($"{LOG_PREFIX} {report}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{report}\nPress Ctrl+S to save the scene, then build the APK and the Windows viewer.", DIALOG_OK);
    }

    [MenuItem(MENU_BUILD)]
    private static void BuildFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Stop Play Mode first.", DIALOG_OK);
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string report = BuildViewer(SceneManager.GetActiveScene());
        Debug.Log($"{LOG_PREFIX} {report}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, report, DIALOG_OK);
    }

    public static string Setup(Scene scene)
    {
        XROrigin rig = TempleTourSetupMenu.FindInScene<XROrigin>(scene);
        XRInputModalityManager modality = TempleTourSetupMenu.FindInScene<XRInputModalityManager>(scene);
        VrMenuPanel menuPanel = TempleTourSetupMenu.FindInScene<VrMenuPanel>(scene);
        TutorialPanel tutorial = TempleTourSetupMenu.FindInScene<TutorialPanel>(scene);
        TourBanner banner = TempleTourSetupMenu.FindInScene<TourBanner>(scene);
        TourGuide guide = TempleTourSetupMenu.FindInScene<TourGuide>(scene);
        MinimapPanel minimap = TempleTourSetupMenu.FindInScene<MinimapPanel>(scene);
        TempleAreaCulling areaCulling = TempleTourSetupMenu.FindInScene<TempleAreaCulling>(scene);
        TimeOfDayController timeOfDay = TempleTourSetupMenu.FindInScene<TimeOfDayController>(scene);
        VrFlashlight flashlight = TempleTourSetupMenu.FindInScene<VrFlashlight>(scene);
        ScreenFader fader = TempleTourSetupMenu.FindInScene<ScreenFader>(scene);
        TeleportPadVisibility padVisibility = TempleTourSetupMenu.FindInScene<TeleportPadVisibility>(scene);
        // Khong bat buoc: chua co file thuyet minh thi scene khong co object nay
        NarrationPlayer narration = TempleTourSetupMenu.FindInScene<NarrationPlayer>(scene);
        string missing = GetMissing((nameof(XROrigin), rig), (nameof(XRInputModalityManager), modality), (nameof(VrMenuPanel), menuPanel),
            (nameof(TutorialPanel), tutorial), (nameof(TourBanner), banner), (nameof(TourGuide), guide), (nameof(MinimapPanel), minimap),
            (nameof(TempleAreaCulling), areaCulling), (nameof(TimeOfDayController), timeOfDay), (nameof(VrFlashlight), flashlight),
            (nameof(ScreenFader), fader), (nameof(TeleportPadVisibility), padVisibility));
        if (missing.Length > 0 || rig.Camera == null)
        {
            return $"Nothing changed. Open the VrMain scene first; missing: {(missing.Length > 0 ? missing : "rig camera")}.";
        }

        Undo.SetCurrentGroupName(UNDO_NAME);
        int undoGroup = Undo.GetCurrentGroup();
        GameObject oldRoot = TempleTourSetupMenu.FindRoot(scene, ROOT_NAME);
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot);
        }

        GameObject menuRoot = Ref<GameObject>(menuPanel, "menuRoot");
        GameObject tutorialRoot = Ref<GameObject>(tutorial, "panelRoot");
        GameObject bannerRoot = Ref<GameObject>(banner, "panelRoot");
        GameObject[] controllers = { modality.leftController, modality.rightController };

        List<Transform> poses = new List<Transform> { rig.transform, rig.Camera.transform };
        List<GameObject> activeObjects = new List<GameObject>();
        List<LineRenderer> lines = new List<LineRenderer>();
        List<Transform> lineOwners = new List<Transform>();
        foreach (GameObject controller in controllers)
        {
            if (controller == null)
            {
                continue;
            }

            poses.Add(controller.transform);
            AddUnique(activeObjects, controller);
            CollectInteractors(controller, activeObjects, lines, lineOwners);
        }

        foreach (GameObject panel in new[] { menuRoot, tutorialRoot, bannerRoot })
        {
            if (panel != null)
            {
                poses.Add(panel.transform);
            }
        }

        AddUnique(activeObjects, modality.leftHand);
        AddUnique(activeObjects, modality.rightHand);
        AddUnique(activeObjects, menuRoot);
        AddUnique(activeObjects, Ref<GameObject>(menuPanel, "quitConfirmRoot"));
        AddUnique(activeObjects, tutorialRoot);
        AddUnique(activeObjects, bannerRoot);
        AddUnique(activeObjects, Ref<GameObject>(banner, "zoneGroup"));
        AddUnique(activeObjects, Ref<GameObject>(banner, "finalGroup"));
        AddUnique(activeObjects, Ref<GameObject>(minimap, "mapRoot"));

        List<CanvasGroup> groups = new List<CanvasGroup>();
        AddUnique(groups, Ref<CanvasGroup>(banner, "canvasGroup"));
        List<RectTransform> fills = new List<RectTransform>();
        AddUnique(fills, Ref<RectTransform>(tutorial, "progressFill"));

        List<TMP_Text> texts = new List<TMP_Text>();
        AddTexts(texts, menuPanel, "narrationLabel");
        AddTexts(texts, tutorial, "titleText", "bodyText", "actionText", "stepText", "nextLabel");
        AddTexts(texts, banner, "zoneText", "progressText", "titleText", "hintText");
        AddTexts(texts, guide, "menuProgressText");

        List<Graphic> buttonGraphics = new List<Graphic>();
        foreach (Button button in FindAllInScene<Button>(scene))
        {
            AddUnique(buttonGraphics, button.targetGraphic);
        }

        List<TeleportPadHighlight> pads = FindAllInScene<TeleportPadHighlight>(scene);
        List<StandingPadHider> hiders = FindAllInScene<StandingPadHider>(scene);
        int layoutId = ComputeLayoutId(poses, activeObjects, groups, fills, buttonGraphics, lines, texts, pads);

        GameObject root = new GameObject(ROOT_NAME);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        CastBindings bindings = root.AddComponent<CastBindings>();
        SerializedObject serialized = new SerializedObject(bindings);
        serialized.FindProperty("layoutId").intValue = layoutId;
        SetList(serialized, "poses", poses);
        SetList(serialized, "activeObjects", activeObjects);
        SetList(serialized, "groups", groups);
        SetList(serialized, "fills", fills);
        SetList(serialized, "buttonGraphics", buttonGraphics);
        SetList(serialized, "lines", lines);
        SetList(serialized, "lineOwners", lineOwners);
        SetList(serialized, "texts", texts);
        SetList(serialized, "pads", pads);
        SetList(serialized, "standingPadHiders", hiders);
        serialized.FindProperty("areaCulling").objectReferenceValue = areaCulling;
        serialized.FindProperty("timeOfDay").objectReferenceValue = timeOfDay;
        serialized.FindProperty("flashlight").objectReferenceValue = flashlight;
        serialized.FindProperty("screenFader").objectReferenceValue = fader;
        serialized.FindProperty("padVisibility").objectReferenceValue = padVisibility;
        serialized.FindProperty("narration").objectReferenceValue = narration;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject senderRoot = CreateSender(root.transform, bindings);
        GameObject viewerRoot = CreateViewer(root.transform, bindings);
        List<Behaviour> headsetOnly = CollectHeadsetOnly(scene, rig);
        CreateModeSwitch(root, senderRoot, viewerRoot, rig.Camera, headsetOnly, TempleTourSetupMenu.FindInScene<FocusPause>(scene));

        ApplyPlayerSettings();
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);

        StringBuilder report = new StringBuilder();
        report.AppendLine($"Cast is set up, layout {layoutId:X8}.");
        report.AppendLine($"Synced: {poses.Count} moving objects, {activeObjects.Count} panels and rays, {buttonGraphics.Count} buttons, {texts.Count} texts, {lines.Count} ray lines, {pads.Count} pads.");
        report.AppendLine(narration != null
            ? "Audio guide: the viewer plays its own copy when the headset turns it on."
            : "Audio guide: none in this scene, skipped.");
        report.AppendLine($"Turned off in the viewer: {headsetOnly.Count} headset scripts.");
        report.Append("Android: Internet Access is now Require, otherwise the headset may not be allowed to send.");
        return report.ToString();
    }

    // Tu chay Setup Cast truoc: danh sach cu (vua dung lai minimap, bang huong dan...) se build ra EXE thieu UI
    public static string BuildViewer(Scene scene)
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
        {
            return "Windows Build Support is not installed for this Unity version. Add it in Unity Hub > Installs.";
        }

        int oldLayout = GetLayoutId(scene);
        string setupReport = Setup(scene);
        int newLayout = GetLayoutId(scene);
        if (newLayout == 0)
        {
            return setupReport;
        }

        EditorSceneManager.SaveScene(scene);
        BuildTarget oldTarget = EditorUserBuildSettings.activeBuildTarget;
        XRGeneralSettings xrSettings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        XRManagerSettings xrManager = xrSettings != null ? xrSettings.Manager : null;
        List<XRLoader> xrLoaders = xrManager != null ? new List<XRLoader>(xrManager.activeLoaders) : new List<XRLoader>();
        BuildReport build;
        try
        {
            // URP cat shader theo nen tang DANG CHON chu khong theo nen tang dang build: de Android thi EXE mat het shader cua
            // bo do hoa PC, ca ngoi den khong hien
            if (oldTarget != BuildTarget.StandaloneWindows64
                && !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                return "Could not switch the project to Windows, viewer was not built. See the Console.";
            }

            // EXE chi de xem. Go han loader: chi tat "Initialize XR on Startup" thi OpenXR van duoc goi luc chon card do hoa,
            // mo EXE la Meta Link / SteamVR bat len. Editor van can loader nay de thu qua Link nen build xong tra lai
            SetXrLoaders(xrManager, new List<XRLoader>());
            Directory.CreateDirectory(Path.GetDirectoryName(OUTPUT_PATH));
            build = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene.path },
                locationPathName = OUTPUT_PATH,
                targetGroup = BuildTargetGroup.Standalone,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
        }
        finally
        {
            SetXrLoaders(xrManager, xrLoaders);
            // Tra ve Android de lan bam Build ke tiep van ra APK
            if (EditorUserBuildSettings.activeBuildTarget != oldTarget)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(oldTarget), oldTarget);
            }
        }

        if (build.summary.result != BuildResult.Succeeded)
        {
            return $"Viewer build failed: {build.summary.result}, {build.summary.totalErrors} errors. See the Console.";
        }

        string apkNote = oldLayout == newLayout
            ? "The synced objects did not change since the last setup."
            : "The synced objects changed: build the APK again too, or the viewer will say the two builds do not match.";
        return $"Viewer built: {Path.GetFullPath(OUTPUT_PATH)}\n{apkNote}";
    }

    private static void SetXrLoaders(XRManagerSettings manager, List<XRLoader> loaders)
    {
        if (manager == null)
        {
            return;
        }

        if (!manager.TrySetLoaders(loaders))
        {
            Debug.LogWarning($"{LOG_PREFIX} Could not change the XR loaders for Windows. Check Project Settings > XR Plug-in Management.");
        }

        EditorUtility.SetDirty(manager);
        AssetDatabase.SaveAssets();
    }

    private static int GetLayoutId(Scene scene)
    {
        CastBindings bindings = TempleTourSetupMenu.FindInScene<CastBindings>(scene);
        return bindings != null ? bindings.LayoutId : 0;
    }

    private static void ApplyPlayerSettings()
    {
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.resizableWindow = true;
        // 2 cua so cung mo thi cua so sau khong nhan duoc gi (chung 1 cong)
        PlayerSettings.forceSingleInstance = true;
    }

    // Tia cua tay cam nam trong cac interactor; duong ke cua chu thich tay cam thi may tinh tu ve lai duoc
    private static void CollectInteractors(GameObject controller, List<GameObject> activeObjects, List<LineRenderer> lines, List<Transform> lineOwners)
    {
        foreach (XRBaseInteractor interactor in controller.GetComponentsInChildren<XRBaseInteractor>(true))
        {
            AddUnique(activeObjects, interactor.gameObject);
            foreach (LineRenderer line in interactor.GetComponentsInChildren<LineRenderer>(true))
            {
                if (lines.Contains(line))
                {
                    continue;
                }

                AddUnique(activeObjects, line.gameObject);
                lines.Add(line);
                lineOwners.Add(controller.transform);
            }
        }
    }

    private static List<Behaviour> CollectHeadsetOnly(Scene scene, XROrigin rig)
    {
        List<Behaviour> result = new List<Behaviour>();
        foreach (MonoBehaviour behaviour in rig.GetComponentsInChildren<MonoBehaviour>(true))
        {
            // Script bi mat (missing) tra ve null
            if (behaviour != null && IsHeadsetScript(behaviour.GetType()))
            {
                result.Add(behaviour);
            }
        }

        AddUnique(result, TempleTourSetupMenu.FindInScene<InputReader>(scene));
        AddUnique(result, TempleTourSetupMenu.FindInScene<TutorialPanel>(scene));
        AddUnique(result, TempleTourSetupMenu.FindInScene<TourGuide>(scene));
        AddUnique(result, TempleTourSetupMenu.FindInScene<TourBanner>(scene));
        AddUnique(result, TempleTourSetupMenu.FindInScene<InteractionFeedback>(scene));
        // Chuot tren may tinh khong duoc bam trung nut Thoat trong menu cua khach
        foreach (EventSystem eventSystem in FindAllInScene<EventSystem>(scene))
        {
            AddUnique(result, eventSystem);
            foreach (BaseInputModule module in eventSystem.GetComponents<BaseInputModule>())
            {
                AddUnique(result, module);
            }
        }

        return result;
    }

    private static bool IsHeadsetScript(Type type)
    {
        string typeNamespace = type.Namespace ?? string.Empty;
        foreach (string prefix in HEADSET_NAMESPACES)
        {
            if (typeNamespace.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static GameObject CreateSender(Transform parent, CastBindings bindings)
    {
        GameObject holder = new GameObject(SENDER_NAME);
        holder.transform.SetParent(parent, false);
        SerializedObject serialized = new SerializedObject(holder.AddComponent<CastSender>());
        serialized.FindProperty("bindings").objectReferenceValue = bindings;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return holder;
    }

    private static GameObject CreateViewer(Transform parent, CastBindings bindings)
    {
        GameObject holder = new GameObject(VIEWER_NAME);
        holder.transform.SetParent(parent, false);
        CastReceiver receiver = holder.AddComponent<CastReceiver>();
        SerializedObject serializedReceiver = new SerializedObject(receiver);
        serializedReceiver.FindProperty("bindings").objectReferenceValue = bindings;
        serializedReceiver.ApplyModifiedPropertiesWithoutUndo();

        GameObject canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(holder.transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = STATUS_SORTING_ORDER;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = STATUS_REFERENCE;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // Sat mep duoi: luc mat tin hieu van xem duoc hinh cuoi
        Image background = VrUiStyle.CreateImage("Status", canvasObject.GetComponent<RectTransform>(), Vector2.zero, STATUS_SIZE, VrUiStyle.PANEL, VrUiStyle.PANEL_RADIUS);
        RectTransform panel = background.rectTransform;
        panel.anchorMin = new Vector2(0.5f, 0f);
        panel.anchorMax = new Vector2(0.5f, 0f);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0f, STATUS_BOTTOM_MARGIN);
        TMP_Text message = VrUiStyle.CreateText("Message", panel, Vector2.zero, STATUS_TEXT_SIZE, STATUS_FONT, VrUiStyle.TEXT,
            FontStyles.Normal, TextAlignmentOptions.Center);

        SerializedObject serializedStatus = new SerializedObject(holder.AddComponent<CastStatusPanel>());
        serializedStatus.FindProperty("receiver").objectReferenceValue = receiver;
        serializedStatus.FindProperty("panelRoot").objectReferenceValue = panel.gameObject;
        serializedStatus.FindProperty("messageText").objectReferenceValue = message;
        serializedStatus.ApplyModifiedPropertiesWithoutUndo();

        int uiLayer = LayerMask.NameToLayer(LAYER_UI);
        foreach (Transform child in canvasObject.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = uiLayer;
        }

        holder.SetActive(false);
        return holder;
    }

    private static void CreateModeSwitch(GameObject root, GameObject senderRoot, GameObject viewerRoot, Camera camera, List<Behaviour> headsetOnly, FocusPause focusPause)
    {
        // FocusPause van nhan su kien mat focus khi bi tat: phai tat ca object, neu khong bam ra cua so khac la canh dung hinh
        List<GameObject> headsetOnlyObjects = new List<GameObject>();
        AddUnique(headsetOnlyObjects, focusPause != null ? focusPause.gameObject : null);
        SerializedObject serialized = new SerializedObject(root.AddComponent<CastModeSwitch>());
        serialized.FindProperty("senderRoot").objectReferenceValue = senderRoot;
        serialized.FindProperty("viewerRoot").objectReferenceValue = viewerRoot;
        serialized.FindProperty("viewCamera").objectReferenceValue = camera;
        SetList(serialized, "headsetOnly", headsetOnly);
        SetList(serialized, "headsetOnlyObjects", headsetOnlyObjects);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // Dau van tay theo duong dan cua tung object, dung thu tu (FNV-1a). 0 = chua setup
    private static int ComputeLayoutId(params System.Collections.IList[] lists)
    {
        uint hash = 2166136261;
        foreach (System.Collections.IList list in lists)
        {
            hash = Hash(hash, list.Count.ToString());
            foreach (object item in list)
            {
                hash = Hash(hash, GetPath(item is GameObject gameObject ? gameObject.transform : ((Component)item).transform));
            }
        }

        return hash == 0 ? 1 : unchecked((int)hash);
    }

    private static uint Hash(uint hash, string text)
    {
        foreach (char character in text)
        {
            hash = unchecked((hash ^ character) * 16777619);
        }

        return unchecked((hash ^ '|') * 16777619);
    }

    private static string GetPath(Transform transform)
    {
        return transform.parent != null ? $"{GetPath(transform.parent)}/{transform.name}" : transform.name;
    }

    private static T Ref<T>(Component owner, string property) where T : UnityEngine.Object
    {
        return new SerializedObject(owner).FindProperty(property).objectReferenceValue as T;
    }

    private static void AddTexts(List<TMP_Text> texts, Component owner, params string[] properties)
    {
        foreach (string property in properties)
        {
            AddUnique(texts, Ref<TMP_Text>(owner, property));
        }
    }

    private static void AddUnique<T>(List<T> list, T item) where T : UnityEngine.Object
    {
        if (item != null && !list.Contains(item))
        {
            list.Add(item);
        }
    }

    private static void SetList<T>(SerializedObject serialized, string property, List<T> items) where T : UnityEngine.Object
    {
        SerializedProperty list = serialized.FindProperty(property);
        list.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }

    private static List<T> FindAllInScene<T>(Scene scene) where T : Component
    {
        List<T> result = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            result.AddRange(root.GetComponentsInChildren<T>(true));
        }

        return result;
    }

    private static string GetMissing(params (string name, Component component)[] items)
    {
        List<string> missing = new List<string>();
        foreach ((string name, Component component) in items)
        {
            if (component == null)
            {
                missing.Add(name);
            }
        }

        return string.Join(", ", missing);
    }
}
