using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

// Gan TeleportPadVisibility len TeleportPoints: be chi hien khi dang ngam tia teleport.
// Cong (TemplePortals) khong an: co nhan ten, nguoi choi can thay de biet cho vao / ra den.
// Khong tao / xoa / doi be nao, chay lai an toan. Them / sinh lai be thi chay lai
public static class TeleportPadVisibilityMenu
{
    private const string MENU_SETUP = "Tools/DenMau/Show Pads Only When Aiming";
    private const string DIALOG_TITLE = "Show Pads Only When Aiming";
    private const string DIALOG_OK = "OK";
    private const string TELEPORT_ROOT_NAME = "TeleportPoints";
    private const string PAD_RENDERER_PROPERTY = "padRenderer";
    private const string TELEPORT_INTERACTOR_PROPERTY = "m_TeleportInteractor";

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
        GameObject root = FindRoot(scene);
        List<XRBaseInteractor> interactors = FindTeleportInteractors(scene);
        if (root == null || interactors.Count == 0)
        {
            return $"Nothing changed. Needed: '{TELEPORT_ROOT_NAME}' and an XR rig whose Controller Input Action Manager has a Teleport Interactor.";
        }

        List<Renderer> padRenderers = new List<Renderer>();
        foreach (TeleportPadHighlight pad in root.GetComponentsInChildren<TeleportPadHighlight>(true))
        {
            Renderer padRenderer = (Renderer)new SerializedObject(pad).FindProperty(PAD_RENDERER_PROPERTY).objectReferenceValue;
            if (padRenderer != null)
            {
                padRenderers.Add(padRenderer);
            }
        }

        if (padRenderers.Count == 0)
        {
            return $"Nothing changed. No pads found under '{TELEPORT_ROOT_NAME}'.";
        }

        TeleportPadVisibility visibility = root.GetComponent<TeleportPadVisibility>();
        if (visibility == null)
        {
            visibility = Undo.AddComponent<TeleportPadVisibility>(root);
        }

        SerializedObject serialized = new SerializedObject(visibility);
        AmbienceSetupMenu.AssignArray(serialized, "teleportInteractors", interactors);
        AmbienceSetupMenu.AssignArray(serialized, "padRenderers", padRenderers);
        serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        return $"{padRenderers.Count} pads now show only while one of {interactors.Count} teleport rays is out. Portals stay visible.";
    }

    private static GameObject FindRoot(Scene scene)
    {
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            if (sceneRoot.name == TELEPORT_ROOT_NAME)
            {
                return sceneRoot;
            }
        }

        return null;
    }

    private static List<XRBaseInteractor> FindTeleportInteractors(Scene scene)
    {
        List<XRBaseInteractor> result = new List<XRBaseInteractor>();
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            foreach (ControllerInputActionManager manager in sceneRoot.GetComponentsInChildren<ControllerInputActionManager>(true))
            {
                // Tay bat Smooth Motion (mac dinh tay trai cua Starter Assets) bi tat nut teleport: tia teleport tay do khong bao gio bat
                if (manager.smoothMotionEnabled)
                {
                    continue;
                }

                XRBaseInteractor interactor = new SerializedObject(manager).FindProperty(TELEPORT_INTERACTOR_PROPERTY).objectReferenceValue as XRBaseInteractor;
                if (interactor != null && !result.Contains(interactor))
                {
                    result.Add(interactor);
                }
            }
        }

        return result;
    }
}
