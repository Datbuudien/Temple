using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

// Dien cau hinh de xuat ban len kenh thu nghiem cua Meta (Alpha / Beta): ten, logo, man hinh cho, va cac muc Meta bat buoc trong manifest.
// Khong dung toi keystore: mat khau do nguoi dung tu tao va giu. Chay lai an toan
public static class ReleaseBuildMenu
{
    private const string MENU_SETUP = "Tools/DenMau/Setup Release Build";
    private const string DIALOG_TITLE = "Setup Release Build";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[ReleaseBuild]";

    private const string COMPANY_NAME = "GEOVR";
    private const string APP_NAME = "Đền Mẫu";
    private const string ICON_PATH = "Assets/_Denmau/Textures/Branding/T_AppIcon.png";
    private const string SPLASH_PATH = "Assets/_Denmau/Textures/Branding/T_SplashLogo.png";
    private const string MAIN_SCENE_PATH = "Assets/_Denmau/Scenes/VrMain.unity";
    // Meta bat buoc target 34, app VR khong duoc cao hon
    private const AndroidSdkVersions TARGET_SDK = AndroidSdkVersions.AndroidApiLevel34;

    [MenuItem(MENU_SETUP)]
    private static void SetupFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Stop Play Mode first.", DIALOG_OK);
            return;
        }

        string report = Setup();
        Debug.Log($"{LOG_PREFIX} {report}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, report, DIALOG_OK);
    }

    public static string Setup()
    {
        StringBuilder report = new StringBuilder();
        PlayerSettings.companyName = COMPANY_NAME;
        PlayerSettings.productName = APP_NAME;
        report.AppendLine($"Name: {APP_NAME} ({COMPANY_NAME}), package {PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)}.");
        report.AppendLine($"Icon: {ApplyIcon()}");
        report.AppendLine($"Splash: {ApplySplash()}");

        PlayerSettings.Android.targetSdkVersion = TARGET_SDK;
        // Meta chi nhan installLocation = auto
        PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
        // Meta tu choi APK khong khoa ngang (Unity mac dinh Auto Rotation = fullUser)
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        report.AppendLine($"Android: target API {(int)TARGET_SDK}, install location Automatic, landscape.");
        // Mo menu nut Meta la app mat focus. Tat muc nay thi Input System bo het du lieu dau kinh luc do: camera dung yen, ca canh dinh theo dau, gay chong mat
        PlayerSettings.runInBackground = true;
        report.AppendLine("Run In Background: on, the view keeps following the head while the Meta menu is open.");

        report.AppendLine($"Scenes: {ApplyScenes()}");
        EditorUserBuildSettings.development = false;
        EditorUserBuildSettings.buildAppBundle = false;
        report.AppendLine("Build: APK, Development Build off.");
        report.Append(PlayerSettings.Android.useCustomKeystore && !string.IsNullOrEmpty(PlayerSettings.Android.keystoreName)
            ? $"Keystore: {PlayerSettings.Android.keystoreName}."
            : "Keystore: NOT SET. Create one in Project Settings > Player > Publishing Settings before uploading to Meta.");
        AssetDatabase.SaveAssets();
        return report.ToString();
    }

    private static string ApplyIcon()
    {
        ConfigureTexture(ICON_PATH);
        Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(ICON_PATH);
        if (icon == null)
        {
            return $"skipped, {ICON_PATH} not found.";
        }

        // Icon mac dinh: Unity tu thu nho ra moi co cua Android
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        return "set.";
    }

    // Man hinh cho do he thong Quest hien ngay khi mo app; tat man hinh rieng cua Unity de khong hien 2 cai lien nhau
    private static string ApplySplash()
    {
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        string unityNote = PlayerSettings.SplashScreen.show ? "Unity splash is still on (license does not allow turning it off)" : "Unity splash off";

        ConfigureTexture(SPLASH_PATH);
        Texture2D splash = AssetDatabase.LoadAssetAtPath<Texture2D>(SPLASH_PATH);
        OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        MetaQuestFeature quest = settings != null ? settings.GetFeature<MetaQuestFeature>() : null;
        if (splash == null || quest == null)
        {
            return $"{unityNote}; logo skipped, {SPLASH_PATH} or the Meta Quest Support feature not found.";
        }

        SerializedObject serialized = new SerializedObject(quest);
        serialized.FindProperty("systemSplashScreen").objectReferenceValue = splash;
        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(quest);
        return $"{unityNote}, logo shown by the headset while loading.";
    }

    // Chi giu scene chinh: SampleScene mau cua Unity dang bi dong goi kem
    private static string ApplyScenes()
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        bool hasMain = false;
        foreach (EditorBuildSettingsScene scene in scenes)
        {
            scene.enabled = scene.path == MAIN_SCENE_PATH;
            hasMain |= scene.enabled;
        }

        if (!hasMain)
        {
            return $"not changed, {MAIN_SCENE_PATH} is not in the build list.";
        }

        EditorBuildSettings.scenes = scenes;
        return "only VrMain.";
    }

    private static void ConfigureTexture(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            return;
        }

        bool isReady = importer.npotScale == TextureImporterNPOTScale.None && !importer.mipmapEnabled
            && importer.textureCompression == TextureImporterCompression.Uncompressed;
        if (isReady)
        {
            return;
        }

        importer.npotScale = TextureImporterNPOTScale.None;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }
}
