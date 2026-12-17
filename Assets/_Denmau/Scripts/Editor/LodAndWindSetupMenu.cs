using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 1 lan bam: gan LODGroup cho ca 2 model + cay va co trong khuon vien bay theo gio. Chay lai an toan
public static class LodAndWindSetupMenu
{
    private const string MENU_SETUP = "Tools/DenMau/Setup LOD And Wind";
    private const string DIALOG_TITLE = "Setup LOD And Wind";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[LodAndWindSetup]";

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
        GameObject grounds = TempleTourSetupMenu.FindGrounds(scene);
        GameObject temple = TempleTourSetupMenu.FindTemple(scene);
        if (grounds == null || temple == null)
        {
            return "Nothing changed. Open the VrMain scene first.";
        }

        Undo.SetCurrentGroupName(DIALOG_TITLE);
        int undoGroup = Undo.GetCurrentGroup();
        StringBuilder report = new StringBuilder();
        report.AppendLine($"{grounds.name}: {LodGroupBuilder.Build(grounds)}.");
        report.AppendLine($"{temple.name}: {LodGroupBuilder.Build(temple)}.");
        report.AppendLine($"Trees: {FoliageWindBuilder.Build(grounds)}");
        report.AppendLine($"Flag: {FlagWindBuilder.Build(scene, grounds)}");
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"{LOG_PREFIX} {report}");
        return report.ToString();
    }
}
