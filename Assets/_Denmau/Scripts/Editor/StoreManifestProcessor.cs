using System.IO;
using System.Xml.Linq;
using UnityEditor.Android;
using UnityEngine;

// Meta kiem tra luc upload: activity phai co excludeFromRecents = true va khoa ngang; Unity va goi OpenXR khong tu dam bao
public class StoreManifestProcessor : IPostGenerateGradleAndroidProject
{
    private const string LOG_PREFIX = "[StoreManifest]";
    private const string MANIFEST_RELATIVE_PATH = "src/main/AndroidManifest.xml";
    private const string APPLICATION_ELEMENT = "application";
    private const string ACTIVITY_ELEMENT = "activity";
    private const string EXCLUDE_FROM_RECENTS = "excludeFromRecents";
    private const string TRUE_VALUE = "true";
    private const string SCREEN_ORIENTATION = "screenOrientation";
    private const string LANDSCAPE_VALUE = "landscape";
    private const int RUN_AFTER_XR_PACKAGES = 100;

    private static readonly XNamespace ANDROID_NAMESPACE = "http://schemas.android.com/apk/res/android";

    // Chay sau cac goi XR vi chung ghi lai cung file nay
    public int callbackOrder => RUN_AFTER_XR_PACKAGES;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifestPath = Path.Combine(path, MANIFEST_RELATIVE_PATH);
        if (!File.Exists(manifestPath))
        {
            Debug.LogWarning($"{LOG_PREFIX} {manifestPath} not found, manifest was not patched.");
            return;
        }

        XDocument manifest = XDocument.Load(manifestPath);
        XElement application = manifest.Root.Element(APPLICATION_ELEMENT);
        if (application == null)
        {
            Debug.LogWarning($"{LOG_PREFIX} No <{APPLICATION_ELEMENT}> in {manifestPath}, manifest was not patched.");
            return;
        }

        foreach (XElement activity in application.Elements(ACTIVITY_ELEMENT))
        {
            activity.SetAttributeValue(ANDROID_NAMESPACE + EXCLUDE_FROM_RECENTS, TRUE_VALUE);
            // Phong khi ai do doi lai Default Orientation trong Player Settings
            activity.SetAttributeValue(ANDROID_NAMESPACE + SCREEN_ORIENTATION, LANDSCAPE_VALUE);
        }

        manifest.Save(manifestPath);
    }
}
