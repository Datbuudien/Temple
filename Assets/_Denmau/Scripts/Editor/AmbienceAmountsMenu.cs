using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Ap so luong la roi + do sang den pin (hang so trong LeafParticleBuilder / FlashlightBuilder) len scene dang mo
// ma khong dung lai: Setup Ambience ghi de bo mau Morning, Setup Night, Flag And Hints dung lai ca den cot. Chay lai an toan
public static class AmbienceAmountsMenu
{
    private const string MENU_APPLY = "Tools/DenMau/Apply Leaf And Flashlight Amounts";
    private const string DIALOG_TITLE = "Apply Leaf And Flashlight Amounts";
    private const string DIALOG_OK = "OK";

    [MenuItem(MENU_APPLY)]
    private static void ApplyFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Stop Play Mode first.", DIALOG_OK);
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        string report = $"{LeafParticleBuilder.ApplyAmounts(scene)}\n{FlashlightBuilder.ApplyIntensity(scene)}";
        EditorSceneManager.MarkSceneDirty(scene);
        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{report}\nPress Ctrl+S to save the scene.", DIALOG_OK);
    }
}
