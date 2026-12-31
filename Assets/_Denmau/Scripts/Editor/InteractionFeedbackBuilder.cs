using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;

// Dung InteractionFeedback (rung tay cam + tieng khi bam nut). Goi SAU CUNG trong Setup Visitor Guide: luc do moi nut da co mat.
// Muon doi tieng: thay file .wav cung ten trong Audio/UI
public static class InteractionFeedbackBuilder
{
    private const string ROOT_NAME = "InteractionFeedback";
    private const string UNDO_NAME = "Build Interaction Feedback";
    private const string AUDIO_FOLDER = "Assets/_Denmau/Audio/UI/";
    private const string HOVER_CLIP = "ui_hover.wav";
    private const string CLICK_CLIP = "ui_click.wav";
    private const string TELEPORT_CLIP = "teleport.wav";
    private const string NEW_STOP_CLIP = "tour_new_stop.wav";
    private const string FINISH_CLIP = "tour_finish.wav";

    public static string Build(Scene scene, XROrigin rig, InputReader inputReader, TeleportationProvider provider, TourGuide tourGuide, NarrationPlayer narration)
    {
        XRUIInputModule inputModule = TempleTourSetupMenu.FindInScene<XRUIInputModule>(scene);
        HapticImpulsePlayer leftHaptics = FindHaptics(rig, ControllerHintBuilder.LEFT_CONTROLLER_NAME);
        HapticImpulsePlayer rightHaptics = FindHaptics(rig, ControllerHintBuilder.RIGHT_CONTROLLER_NAME);
        if (inputModule == null || leftHaptics == null || rightHaptics == null)
        {
            return "skipped, EventSystem with XR UI Input Module or a controller's Haptic Impulse Player not found.";
        }

        GameObject oldRoot = TempleTourSetupMenu.FindRoot(scene, ROOT_NAME);
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot);
        }

        GameObject root = new GameObject(ROOT_NAME);
        SceneManager.MoveGameObjectToScene(root, scene);
        AudioSource source = root.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;

        List<Button> buttons = new List<Button>();
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            buttons.AddRange(sceneRoot.GetComponentsInChildren<Button>(true));
        }

        List<string> missingClips = new List<string>();
        InteractionFeedback feedback = root.AddComponent<InteractionFeedback>();
        SerializedObject serialized = new SerializedObject(feedback);
        serialized.FindProperty("uiInputModule").objectReferenceValue = inputModule;
        serialized.FindProperty("inputReader").objectReferenceValue = inputReader;
        serialized.FindProperty("teleportationProvider").objectReferenceValue = provider;
        serialized.FindProperty("tourGuide").objectReferenceValue = tourGuide;
        serialized.FindProperty("narration").objectReferenceValue = narration;
        serialized.FindProperty("leftHaptics").objectReferenceValue = leftHaptics;
        serialized.FindProperty("rightHaptics").objectReferenceValue = rightHaptics;
        serialized.FindProperty("audioSource").objectReferenceValue = source;
        serialized.FindProperty("hoverClip").objectReferenceValue = LoadClip(HOVER_CLIP, missingClips);
        serialized.FindProperty("clickClip").objectReferenceValue = LoadClip(CLICK_CLIP, missingClips);
        serialized.FindProperty("teleportClip").objectReferenceValue = LoadClip(TELEPORT_CLIP, missingClips);
        serialized.FindProperty("newStopClip").objectReferenceValue = LoadClip(NEW_STOP_CLIP, missingClips);
        serialized.FindProperty("finishClip").objectReferenceValue = LoadClip(FINISH_CLIP, missingClips);
        AmbienceSetupMenu.AssignArray(serialized, "buttons", buttons);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Undo.RegisterCreatedObjectUndo(root, UNDO_NAME);
        string note = missingClips.Count > 0 ? $" Missing in {AUDIO_FOLDER}: {string.Join(", ", missingClips)}." : string.Empty;
        return $"vibration + sounds on {buttons.Count} buttons, A, Y, left trigger and teleport.{note}";
    }

    private static HapticImpulsePlayer FindHaptics(XROrigin rig, string controllerName)
    {
        Transform controller = ControllerHintBuilder.FindDeep(rig.transform, controllerName);
        return controller != null ? controller.GetComponentInChildren<HapticImpulsePlayer>(true) : null;
    }

    private static AudioClip LoadClip(string fileName, List<string> missingClips)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AUDIO_FOLDER + fileName);
        if (clip == null)
        {
            missingClips.Add(fileName);
        }

        return clip;
    }
}
