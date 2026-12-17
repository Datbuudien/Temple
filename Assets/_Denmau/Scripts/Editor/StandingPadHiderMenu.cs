using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Gan StandingPadHider vao nhom be trong den chinh. Khong tao / xoa / doi be nao, chay lai an toan
public static class StandingPadHiderMenu
{
    private const string MENU_SETUP = "Tools/DenMau/Hide Pad Under Player";
    private const string DIALOG_TITLE = "Hide Pad Under Player";
    private const string DIALOG_OK = "OK";
    private const string PAD_RENDERER_PROPERTY = "padRenderer";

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
        Transform group = TeleportAnchorGenerator.FindGroup(scene, TempleTourSetupMenu.TEMPLE_PADS_GROUP);
        XROrigin rig = TempleTourSetupMenu.FindInScene<XROrigin>(scene);
        TeleportationProvider provider = TempleTourSetupMenu.FindInScene<TeleportationProvider>(scene);
        if (group == null || rig == null || rig.Camera == null || provider == null)
        {
            return $"Nothing changed. Needed: pads in '{TempleTourSetupMenu.TEMPLE_PADS_GROUP}' and an XR Origin with a Teleportation Provider.";
        }

        List<Renderer> padRenderers = new List<Renderer>();
        foreach (TeleportPadHighlight pad in group.GetComponentsInChildren<TeleportPadHighlight>(true))
        {
            Renderer padRenderer = (Renderer)new SerializedObject(pad).FindProperty(PAD_RENDERER_PROPERTY).objectReferenceValue;
            if (padRenderer != null)
            {
                padRenderers.Add(padRenderer);
            }
        }

        StandingPadHider hider = group.GetComponent<StandingPadHider>();
        if (hider == null)
        {
            hider = Undo.AddComponent<StandingPadHider>(group.gameObject);
        }

        SerializedObject serialized = new SerializedObject(hider);
        serialized.FindProperty("teleportationProvider").objectReferenceValue = provider;
        serialized.FindProperty("head").objectReferenceValue = rig.Camera.transform;
        AmbienceSetupMenu.AssignArray(serialized, "padRenderers", padRenderers);
        serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        return $"{padRenderers.Count} pads in '{group.name}' now hide while the player stands on them.";
    }
}
