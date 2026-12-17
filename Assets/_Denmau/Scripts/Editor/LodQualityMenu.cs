using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Nguoi dung che LOD xa xau (nha o xa chi con 1 khoi, mat cua), 17/12/2026: tra lai luoi LOD goc cua model
// va doi LOD muon hon. Chi dong toi LODGroup / MeshFilter / MeshCollider dang dung luoi da giam. Chay lai an toan
public static class LodQualityMenu
{
    private const string MENU_IMPROVE = "Tools/DenMau/Improve Far LOD Quality";
    private const string DIALOG_TITLE = "Improve Far LOD Quality";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[LodQuality]";

    [MenuItem(MENU_IMPROVE)]
    private static void ImproveFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Stop Play Mode first.", DIALOG_OK);
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        GameObject grounds = TempleTourSetupMenu.FindGrounds(scene);
        GameObject temple = TempleTourSetupMenu.FindTemple(scene);
        if (grounds == null || temple == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Open VrMain: DENMAU and den_chinh_den_mau are needed.", DIALOG_OK);
            return;
        }

        StringBuilder report = new StringBuilder();
        foreach (GameObject model in new[] { grounds, temple })
        {
            report.AppendLine($"{model.name}: {LodSimplifier.Revert(model)}.");
            report.AppendLine($"{model.name}: {LodGroupBuilder.ApplyScreenHeights(model)}.");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        report.AppendLine("Press Ctrl+S to save the scene.");
#if UNITY_EDITOR
        Debug.Log($"{LOG_PREFIX}\n{report}");
#endif
        EditorUtility.DisplayDialog(DIALOG_TITLE, report.ToString(), DIALOG_OK);
    }
}
