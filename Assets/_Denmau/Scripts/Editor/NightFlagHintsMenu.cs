using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 1 lan bam: co bay, den cot sang ban dem, lua nen + nhang tren ban tho, den pin, chu thich nut tren tay cam, anh sang buoi toi nhu Test_3D. Khong dung toi pad, cong, buoi sang.
// Chay lai an toan, nhung mau Evening da chinh tay se ve mac dinh
public static class NightFlagHintsMenu
{
    private const string MENU_SETUP = "Tools/DenMau/Setup Night, Flag And Hints";
    private const string DIALOG_TITLE = "Setup Night, Flag And Hints";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[NightFlagHints]";
    private const string EVENING_PROPERTY = "evening";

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
        XROrigin rig = TempleTourSetupMenu.FindInScene<XROrigin>(scene);
        TimeOfDayController timeOfDay = TempleTourSetupMenu.FindInScene<TimeOfDayController>(scene);
        InputReader inputReader = TempleTourSetupMenu.FindInScene<InputReader>(scene);
        VrMenuPanel menuPanel = TempleTourSetupMenu.FindInScene<VrMenuPanel>(scene);
        if (grounds == null || rig == null || rig.Camera == null || timeOfDay == null || inputReader == null || menuPanel == null)
        {
            return "Nothing changed. Open the VrMain scene and run Setup Temple Tour first.";
        }

        Undo.SetCurrentGroupName(DIALOG_TITLE);
        int undoGroup = Undo.GetCurrentGroup();
        StringBuilder report = new StringBuilder();
        report.AppendLine($"Flag: {FlagWindBuilder.Build(scene, grounds)}");
        report.AppendLine($"Night lamps: {NightLightBuilder.Build(scene, grounds, timeOfDay, rig.Camera.transform)}");
        report.AppendLine($"Altar candles: {AltarFireBuilder.Build(scene, TempleTourSetupMenu.FindTemple(scene), timeOfDay, rig.Camera.transform)}");
        report.AppendLine($"Flashlight: {FlashlightBuilder.Build(scene, rig, timeOfDay, inputReader)}");
        report.AppendLine($"Controller hints: {ControllerHintBuilder.Build(rig, menuPanel)}");
        report.AppendLine($"Evening light: {AmbienceSetupMenu.ResetPreset(timeOfDay, EVENING_PROPERTY)}");
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"{LOG_PREFIX} {report}");
        return report.ToString();
    }
}
