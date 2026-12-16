using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;

// Cau hinh VR cho Quest + dung scene VR nen. Chay lai an toan: scene da co thi giu nguyen, khong dung de len
public static class VrProjectSetupMenu
{
    private const string MENU_SETUP = "Tools/DenMau/Setup VR";
    private const string DIALOG_TITLE = "Setup VR";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[VrProjectSetup]";

    private const string XR_LOADER_SETTINGS_KEY = "com.unity.xr.management.loader_settings";
    private const string XR_LOADER_SETTINGS_PATH = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
    private const string OPENXR_SETTINGS_KEY = "com.unity.xr.openxr.settings4";
    private const string OPENXR_SETTINGS_PATH = "Assets/XR/Settings/OpenXRPackageSettings.asset";

    private const string ANDROID_APPLICATION_ID = "com.datdenmau.vr";
    // Android 12L: muc toi thieu cua Quest, giong Test_3D
    private const int ANDROID_MIN_SDK = 32;

    private const string SCENE_FOLDER = "Assets/_Denmau/Scenes";
    private const string SCENE_PATH = SCENE_FOLDER + "/VrMain.unity";
    private const string SAMPLES_ROOT = "Assets/Samples/XR Interaction Toolkit/3.7.0";
    private const string RIG_PREFAB_PATH = SAMPLES_ROOT + "/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    private const string SIMULATOR_PREFAB_PATH = SAMPLES_ROOT + "/XR Device Simulator/XR Device Simulator.prefab";
    private const string TELEPORT_LAYER = "Teleport";
    private const string TAG_EDITOR_ONLY = "EditorOnly";

    private const float FLOOR_SCALE = 2f;
    private const float CUBE_SIZE = 0.2f;
    private static readonly Vector3 CUBE_POSITION = new Vector3(0f, 1f, 0.6f);
    private static readonly Vector3 LIGHT_ANGLES = new Vector3(50f, -30f, 0f);

    [MenuItem(MENU_SETUP)]
    private static void SetupFromMenu()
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

        EditorUtility.DisplayDialog(DIALOG_TITLE, Setup(), DIALOG_OK);
    }

    public static string Setup()
    {
        StringBuilder report = new StringBuilder();
        report.AppendLine($"XR loader settings: {RegisterConfigObject(XR_LOADER_SETTINGS_KEY, XR_LOADER_SETTINGS_PATH)}");
        report.AppendLine($"OpenXR settings: {RegisterConfigObject(OPENXR_SETTINGS_KEY, OPENXR_SETTINGS_PATH)}");
        report.AppendLine($"Android player: {ApplyAndroidPlayerSettings()}");
        report.AppendLine($"VR scene: {CreateSceneIfMissing()}");
        AssetDatabase.SaveAssets();
        Debug.Log($"{LOG_PREFIX} {report}");
        return report.ToString();
    }

    // Package XR vua cai co the tu tao bo settings rong -> ghi de bang asset da cau hinh san cho Quest
    private static string RegisterConfigObject(string key, string assetPath)
    {
        Object settings = AssetDatabase.LoadMainAssetAtPath(assetPath);
        if (settings == null)
        {
            return $"not found at {assetPath}.";
        }

        EditorBuildSettings.AddConfigObject(key, settings, true);
        return "registered.";
    }

    private static string ApplyAndroidPlayerSettings()
    {
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ANDROID_APPLICATION_ID);
        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)ANDROID_MIN_SDK;
        return $"{ANDROID_APPLICATION_ID}, min SDK {ANDROID_MIN_SDK}.";
    }

    private static string CreateSceneIfMissing()
    {
        if (File.Exists(SCENE_PATH))
        {
            AddSceneToBuild();
            return $"already exists at {SCENE_PATH}, kept as is.";
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(RIG_PREFAB_PATH) == null)
        {
            return $"XR rig prefab not found at {RIG_PREFAB_PATH}.";
        }

        if (!AssetDatabase.IsValidFolder(SCENE_FOLDER))
        {
            AssetDatabase.CreateFolder(Path.GetDirectoryName(SCENE_FOLDER), Path.GetFileName(SCENE_FOLDER));
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateLight();
        new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();
        GameObject eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<XRUIInputModule>();
        CreateTeleportFloor();
        CreateGrabCube();
        // Nap prefab SAU khi tao scene: NewScene co the giai phong asset da nap truoc do
        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RIG_PREFAB_PATH));
        string simulatorReport = CreateSimulator();

        if (!EditorSceneManager.SaveScene(scene, SCENE_PATH))
        {
            return $"could not be saved at {SCENE_PATH}.";
        }

        AddSceneToBuild();
        return $"created at {SCENE_PATH}. Device simulator: {simulatorReport}";
    }

    private static void CreateLight()
    {
        GameObject lightObject = new GameObject("Directional Light");
        lightObject.transform.rotation = Quaternion.Euler(LIGHT_ANGLES);
        Light sun = lightObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
    }

    private static void CreateTeleportFloor()
    {
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Teleport Floor";
        floor.transform.localScale = new Vector3(FLOOR_SCALE, 1f, FLOOR_SCALE);
        TeleportationArea area = floor.AddComponent<TeleportationArea>();
        // Tia teleport cua rig chi bat interaction layer nay
        area.interactionLayers = InteractionLayerMask.GetMask(TELEPORT_LAYER);
        area.matchDirectionalInput = true;
    }

    private static void CreateGrabCube()
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Grab Test Cube";
        cube.transform.position = CUBE_POSITION;
        cube.transform.localScale = Vector3.one * CUBE_SIZE;
        cube.AddComponent<XRGrabInteractable>();
        // Khong co ban do: de lo lung cho de cam, khong roi xuong san
        Rigidbody body = cube.GetComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;
    }

    // TAT san: bat len se tranh input voi kinh that. Tag EditorOnly de khong lot vao ban build
    private static string CreateSimulator()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SIMULATOR_PREFAB_PATH);
        if (prefab == null)
        {
            return $"not found at {SIMULATOR_PREFAB_PATH}.";
        }

        GameObject simulator = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        simulator.tag = TAG_EDITOR_ONLY;
        simulator.SetActive(false);
        return "added, turned off.";
    }

    // Scene VR dung dau de app mo thang vao VR; cac scene khac giu nguyen phia sau
    private static void AddSceneToBuild()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(scene => scene.path == SCENE_PATH))
        {
            return;
        }

        scenes.Insert(0, new EditorBuildSettingsScene(SCENE_PATH, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
