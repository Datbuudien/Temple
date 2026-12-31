using System.Collections.Generic;
using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

// Toi uu cho Quest 3 qua API cua Unity (khong sua tay file settings, Editor dang mo se ghi de). Chay lai an toan.
// KHONG dong toi bong den cot (atlas 2048, bat bong den phu): nguoi dung yeu cau giu y chang Test_3D, do NightLightBuilder dat
public static class QuestOptimizationMenu
{
    private const string MENU_APPLY = "Tools/DenMau/Apply Quest Optimizations";
    private const string DIALOG_TITLE = "Apply Quest Optimizations";
    private const string DIALOG_OK = "OK";
    private const string UNDO_NAME = "Apply Quest Optimizations";

    private const string MOBILE_PIPELINE_PATH = "Assets/Settings/Mobile_RPAsset.asset";
    private const string OPENXR_SETTINGS_KEY = "com.unity.xr.openxr.settings4";
    // Ban sao cu do OpenXR tao ra, khong duoc tham chieu: de lai de sua nham
    private const string STALE_OPENXR_SETTINGS_PATH = "Assets/XR/Settings/OpenXR Package Settings.asset";

    // Nguoi dung chay tren Quest 3; 3S cung chip XR2 Gen 2 nen giu. Quest 1/2/Pro yeu hon, scene nay khong nham toi
    private static readonly string[] KEPT_DEVICE_MANIFEST_NAMES = { "eureka", "quest3s" };

    private const string PERFORMANCE_ROOT_NAME = "QuestPerformance";
    private const string TELEPORT_ROOT_NAME = "TeleportPoints";
    private const string GROUNDS_PADS_GROUP = "TempleGrounds";
    private static readonly string[] GROUNDS_ROOT_NAMES = { "Birds", "WindLeaves", "WindDetails", "NightLights", VisitorGuideMenu.DIRECTION_SIGNS_ROOT_NAME };
    private static readonly string[] TEMPLE_ROOT_NAMES = { "AltarFires", TempleSoundMenu.ROOT_NAME };

    // Gan mat qua (tay cam, menu) van khong bi cat; 0.01 lam do sau thieu chinh xac -> mat nhap nhay
    private const float CAMERA_NEAR = 0.05f;
    private const float CAMERA_FAR = 500f;
    // Bong mat troi: xa hon muc nay khong thay ro tren kinh, ma moi vat trong tam deu phai ve them 1 lan vao shadow map
    private const float SHADOW_DISTANCE = 30f;
    // 1024 cho 30 m = moi o bong ~6 cm: la cay do bong thanh cac cham lom dom. 2048 + loc mem Low (4 mau) van nhe tren Quest 3.
    // Loc mem dung chung voi den cot tren Quest: TimeOfDayController de mat troi Hard buoi toi nen bong den cot khong doi
    private const int MAIN_LIGHT_SHADOW_RESOLUTION = 2048;
    private const int MSAA_SAMPLES = 4;
    private const float RENDER_SCALE = 1f;
    // Diem den cua cong nam sat san den: noi vung model them chut cho chac
    private const float TEMPLE_BOUNDS_PADDING = 1f;

    // Phai khop RECORD_PATH trong ShaderWarmup (Editor luu ban ghi gui tu kinh vao day, thu muc phai co san)
    private const string GRAPHICS_STATE_PARENT_FOLDER = "Assets/_Denmau/Data";
    private const string GRAPHICS_STATE_FOLDER_NAME = "GraphicsState";
    private const string GRAPHICS_STATE_FOLDER = GRAPHICS_STATE_PARENT_FOLDER + "/" + GRAPHICS_STATE_FOLDER_NAME;
    private const string GRAPHICS_STATE_FILTER = "t:GraphicsStateCollection";
    private const string WARMUP_COLLECTIONS_PROPERTY = "collections";
    private const string WARMUP_RECORD_PROPERTY = "recordOnDevice";

    [MenuItem(MENU_APPLY)]
    private static void ApplyFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Stop Play Mode first.", DIALOG_OK);
            return;
        }

        StringBuilder report = new StringBuilder();
        report.AppendLine(ApplyPipeline());
        report.AppendLine(ApplyPlayerSettings());
        report.AppendLine(ApplyOpenXr());
        report.AppendLine(ApplyScene(SceneManager.GetActiveScene()));
        report.AppendLine("Press Ctrl+S to save the scene.");
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog(DIALOG_TITLE, report.ToString(), DIALOG_OK);
    }

    private static string ApplyPipeline()
    {
        UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MOBILE_PIPELINE_PATH);
        if (pipeline == null)
        {
            return $"URP: '{MOBILE_PIPELINE_PATH}' not found, skipped.";
        }

        SerializedObject serialized = new SerializedObject(pipeline);
        // Khong co post-processing: HDR chi them 1 lan ve toan man hinh + bang thong, hinh khong khac
        serialized.FindProperty("m_SupportsHDR").boolValue = false;
        // MSAA re tren GPU kieu tile cua Quest; render scale 0.8 lam mo chu, phan GPU bu bang foveation
        serialized.FindProperty("m_MSAA").intValue = MSAA_SAMPLES;
        serialized.FindProperty("m_RenderScale").floatValue = RENDER_SCALE;
        serialized.FindProperty("m_ShadowDistance").floatValue = SHADOW_DISTANCE;
        serialized.FindProperty("m_MainLightShadowmapResolution").intValue = MAIN_LIGHT_SHADOW_RESOLUTION;
        serialized.FindProperty("m_SoftShadowsSupported").boolValue = true;
        serialized.FindProperty("m_SoftShadowQuality").intValue = (int)SoftShadowQuality.Low;
        // Scene khong dung cac tinh nang nay: tat de bot bien the shader va chi phi tung pixel
        serialized.FindProperty("m_SupportDataDrivenLensFlare").boolValue = false;
        serialized.FindProperty("m_SupportScreenSpaceLensFlare").boolValue = false;
        serialized.FindProperty("m_SupportsLightLayers").boolValue = false;
        serialized.FindProperty("m_SupportsLightCookies").boolValue = false;
        serialized.FindProperty("m_SupportsTerrainHoles").boolValue = false;
        serialized.FindProperty("m_EnableLODCrossFade").boolValue = false;
        serialized.FindProperty("m_ReflectionProbeBlending").boolValue = false;
        serialized.FindProperty("m_ReflectionProbeBoxProjection").boolValue = false;
        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(pipeline);
        return $"URP: HDR off, MSAA {MSAA_SAMPLES}x, render scale {RENDER_SCALE:0.0}, sun shadows {SHADOW_DISTANCE:0} m {MAIN_LIGHT_SHADOW_RESOLUTION} soft (Low), " +
            "lens flare / light layers / cookies / terrain holes / LOD cross-fade / probe blending off.";
    }

    private static string ApplyPlayerSettings()
    {
        // Quest chay Vulkan; giu GLES3 chi ton gap doi bien the shader va thoi gian build
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
        // Collider tu mesh duoc nau san luc build thay vi luc nap scene tren kinh
        PlayerSettings.bakeCollisionMeshes = true;
        // Bo kenh dinh khong shader nao doc (UV2..UV3 thua trong glb)
        PlayerSettings.stripUnusedMeshComponents = true;
        return "Player: Vulkan only, Prebake Collision Meshes on, Optimize Mesh Data on.";
    }

    private static string ApplyOpenXr()
    {
        OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        if (settings == null)
        {
            return "OpenXR: Android settings not found, skipped.";
        }

        // Can Vulkan + multiview: ca 2 deu da co
        settings.symmetricProjection = true;
        settings.multiviewRenderRegionsOptimizationMode = OpenXRSettings.MultiviewRenderRegionsOptimizationMode.AllPasses;
        EditorUtility.SetDirty(settings);

        StringBuilder result = new StringBuilder("OpenXR: symmetric projection on, multiview render regions (all passes) on");
        MetaQuestFeature quest = settings.GetFeature<MetaQuestFeature>();
        if (quest != null)
        {
            // Feature Meta Quest ghi de len OpenXRSettings luc build: phai dat ca o day
            SerializedObject serialized = new SerializedObject(quest);
            serialized.FindProperty("m_symmetricProjection").boolValue = true;
            serialized.FindProperty("m_multiviewRenderRegionsOptimizationMode").intValue =
                (int)OpenXRSettings.MultiviewRenderRegionsOptimizationMode.AllPasses;
            result.Append($", target devices: {KeepOnlyTargetDevices(serialized.FindProperty("targetDevices"))}");

            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(quest);
        }

        result.Append('.');
        if (DeleteStaleOpenXrSettings())
        {
            result.Append($" Deleted unused '{STALE_OPENXR_SETTINGS_PATH}'.");
        }

        return result.ToString();
    }

    // Tra ve ten cac may con duoc nham toi, de bao lai cho nguoi dung
    private static string KeepOnlyTargetDevices(SerializedProperty devices)
    {
        if (devices == null)
        {
            return "not found";
        }

        List<string> kept = new List<string>();
        for (int i = 0; i < devices.arraySize; i++)
        {
            SerializedProperty device = devices.GetArrayElementAtIndex(i);
            bool keep = System.Array.IndexOf(KEPT_DEVICE_MANIFEST_NAMES, device.FindPropertyRelative("manifestName").stringValue) >= 0;
            device.FindPropertyRelative("enabled").boolValue = keep;
            if (keep)
            {
                kept.Add(device.FindPropertyRelative("visibleName").stringValue);
            }
        }

        return string.Join(" + ", kept);
    }

    private static bool DeleteStaleOpenXrSettings()
    {
        if (AssetDatabase.LoadMainAssetAtPath(STALE_OPENXR_SETTINGS_PATH) == null)
        {
            return false;
        }

        // Chi xoa khi chac chan ban dang dung la file khac
        if (!EditorBuildSettings.TryGetConfigObject(OPENXR_SETTINGS_KEY, out Object active) || active == null
            || AssetDatabase.GetAssetPath(active) == STALE_OPENXR_SETTINGS_PATH)
        {
            return false;
        }

        return AssetDatabase.DeleteAsset(STALE_OPENXR_SETTINGS_PATH);
    }

    private static string ApplyScene(Scene scene)
    {
        XROrigin rig = TempleTourSetupMenu.FindInScene<XROrigin>(scene);
        TeleportationProvider provider = TempleTourSetupMenu.FindInScene<TeleportationProvider>(scene);
        GameObject grounds = TempleTourSetupMenu.FindGrounds(scene);
        GameObject temple = TempleTourSetupMenu.FindTemple(scene);
        if (rig == null || rig.Camera == null || provider == null || grounds == null || temple == null)
        {
            return "Scene: nothing changed. Needed: XR Origin with a Teleportation Provider, DENMAU and den_chinh_den_mau.";
        }

        StringBuilder result = new StringBuilder();
        Camera camera = rig.Camera;
        Undo.RecordObject(camera, UNDO_NAME);
        camera.nearClipPlane = CAMERA_NEAR;
        camera.farClipPlane = CAMERA_FAR;
        PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
        result.Append($"Scene: camera clip {CAMERA_NEAR} - {CAMERA_FAR} m. ");

        GameObject root = FindOrCreateRoot(scene);
        GetOrAddComponent<FoveatedRenderingSetup>(root);
        result.Append("Foveated rendering turns on at start. ");
        result.Append(SetupShaderWarmup(root));
        ScreenFader fader = ScreenFadeBuilder.Build(camera);
        result.Append(fader != null ? "Portals fade to black. " : "Portal fade NOT built: shader DenMau/UI/Screen Fade not found. ");
        result.Append(SetupAreaCulling(scene, root, provider, rig.transform.position, grounds, temple, fader));
        EditorSceneManager.MarkSceneDirty(scene);
        return result.ToString();
    }

    private static string SetupAreaCulling(Scene scene, GameObject root, TeleportationProvider provider, Vector3 rigPosition,
        GameObject grounds, GameObject temple, ScreenFader fader)
    {
        Bounds templeBounds = GetRendererBounds(temple);
        templeBounds.Expand(TEMPLE_BOUNDS_PADDING);

        // Hai model chong nhau ve toa do nen chi phan loai cong theo diem den: diem den nam trong noi that = cong vao den
        List<TemplePortalSign> intoTemple = new List<TemplePortalSign>();
        List<TemplePortalSign> toGrounds = new List<TemplePortalSign>();
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            foreach (TemplePortalSign portal in sceneRoot.GetComponentsInChildren<TemplePortalSign>(true))
            {
                Transform destination = portal.Destination;
                if (destination == null)
                {
                    continue;
                }

                if (templeBounds.Contains(destination.position))
                {
                    intoTemple.Add(portal);
                }
                else
                {
                    toGrounds.Add(portal);
                }
            }
        }

        if (intoTemple.Count == 0 || toGrounds.Count == 0)
        {
            return "Area culling NOT set up: need one portal into the main temple and one back to the grounds (run Rebuild Temple Portals).";
        }

        List<GameObject> groundsObjects = new List<GameObject> { grounds };
        List<GameObject> templeObjects = new List<GameObject> { temple };
        AddRoots(scene, GROUNDS_ROOT_NAMES, groundsObjects);
        AddRoots(scene, TEMPLE_ROOT_NAMES, templeObjects);
        AddGroup(scene, GROUNDS_PADS_GROUP, groundsObjects);
        AddGroup(scene, TempleTourSetupMenu.TEMPLE_PADS_GROUP, templeObjects);
        // Bien cong la nut bam: 2 model chong toa do nen bien cua khu kia phai tat theo khu, khong thi bam nham duoc
        foreach (TemplePortalSign portal in intoTemple)
        {
            groundsObjects.Add(portal.gameObject);
        }

        foreach (TemplePortalSign portal in toGrounds)
        {
            templeObjects.Add(portal.gameObject);
        }

        TempleAreaCulling culling = GetOrAddComponent<TempleAreaCulling>(root);
        SerializedObject serialized = new SerializedObject(culling);
        serialized.FindProperty("teleportationProvider").objectReferenceValue = provider;
        AmbienceSetupMenu.AssignArray(serialized, "portalsIntoTemple", intoTemple);
        AmbienceSetupMenu.AssignArray(serialized, "portalsToGrounds", toGrounds);
        AmbienceSetupMenu.AssignArray(serialized, "groundsObjects", groundsObjects);
        AmbienceSetupMenu.AssignArray(serialized, "templeObjects", templeObjects);
        bool startInTemple = templeBounds.Contains(rigPosition);
        serialized.FindProperty("startInTemple").boolValue = startInTemple;
        serialized.FindProperty("screenFader").objectReferenceValue = fader;
        serialized.ApplyModifiedProperties();

        return $"Area culling: grounds = {Names(groundsObjects)}; temple = {Names(templeObjects)}; " +
            $"start in {(startInTemple ? "main temple" : "grounds")}.";
    }

    private static Bounds GetRendererBounds(GameObject model)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return new Bounds(model.transform.position, Vector3.zero);
        }

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer modelRenderer in renderers)
        {
            bounds.Encapsulate(modelRenderer.bounds);
        }

        return bounds;
    }

    private static void AddRoots(Scene scene, string[] rootNames, List<GameObject> target)
    {
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            if (System.Array.IndexOf(rootNames, sceneRoot.name) >= 0)
            {
                target.Add(sceneRoot);
            }
        }
    }

    private static void AddGroup(Scene scene, string groupName, List<GameObject> target)
    {
        Transform group = TeleportAnchorGenerator.FindGroup(scene, groupName);
        if (group != null && group.parent != null && group.parent.name == TELEPORT_ROOT_NAME)
        {
            target.Add(group.gameObject);
        }
    }

    private static string Names(List<GameObject> objects)
    {
        List<string> names = new List<string>();
        foreach (GameObject item in objects)
        {
            names.Add(item.name);
        }

        return string.Join(", ", names);
    }

    // Gan moi ban ghi PSO trong project (Editor luu o dau cung tim thay); ShaderWarmup tu bo ban khong khop thiet bi.
    // Khong dong toi o Record On Device: nguoi dung tu bat / tat khi can ghi
    private static string SetupShaderWarmup(GameObject root)
    {
        if (!AssetDatabase.IsValidFolder(GRAPHICS_STATE_FOLDER))
        {
            AssetDatabase.CreateFolder(GRAPHICS_STATE_PARENT_FOLDER, GRAPHICS_STATE_FOLDER_NAME);
        }

        List<UnityEngine.Experimental.Rendering.GraphicsStateCollection> found = new List<UnityEngine.Experimental.Rendering.GraphicsStateCollection>();
        foreach (string guid in AssetDatabase.FindAssets(GRAPHICS_STATE_FILTER))
        {
            UnityEngine.Experimental.Rendering.GraphicsStateCollection collection =
                AssetDatabase.LoadAssetAtPath<UnityEngine.Experimental.Rendering.GraphicsStateCollection>(AssetDatabase.GUIDToAssetPath(guid));
            if (collection != null)
            {
                found.Add(collection);
            }
        }

        ShaderWarmup warmup = GetOrAddComponent<ShaderWarmup>(root);
        SerializedObject serialized = new SerializedObject(warmup);
        SerializedProperty collections = serialized.FindProperty(WARMUP_COLLECTIONS_PROPERTY);
        collections.arraySize = found.Count;
        for (int i = 0; i < found.Count; i++)
        {
            collections.GetArrayElementAtIndex(i).objectReferenceValue = found[i];
        }

        serialized.ApplyModifiedProperties();
        bool isRecording = serialized.FindProperty(WARMUP_RECORD_PROPERTY).boolValue;
        string mode = isRecording ? " RECORD ON DEVICE is on: turn it off before the release build." : string.Empty;
        return found.Count == 0
            ? $"Shader warm-up: no recording yet (record one on the headset).{mode} "
            : $"Shader warm-up: {found.Count} recording(s) assigned.{mode} ";
    }

    private static GameObject FindOrCreateRoot(Scene scene)
    {
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            if (sceneRoot.name == PERFORMANCE_ROOT_NAME)
            {
                return sceneRoot;
            }
        }

        GameObject root = new GameObject(PERFORMANCE_ROOT_NAME);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        return root;
    }

    private static T GetOrAddComponent<T>(GameObject target) where T : Component
    {
        T existing = target.GetComponent<T>();
        return existing != null ? existing : Undo.AddComponent<T>(target);
    }
}
