using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Gan den pin vao tay trai cua rig trong scene: than den + luong sang + Spot Light duoi Left Controller,
// VrFlashlight tren object goc rieng. Chay lai = dung lai, khong sinh trung
public static class FlashlightBuilder
{
    private const string UNDO_NAME = "Build Flashlight";
    private const string ROOT_NAME = "VrFlashlight";
    private const string HAND_OBJECT_NAME = "Flashlight";
    private const string HEAD_ANCHOR_NAME = "FlashlightHeadAnchor";
    private const string BODY_MESH_PATH = "Assets/_Denmau/Models/Flashlight/Flashlight_Body.asset";
    private const string BEAM_MESH_PATH = "Assets/_Denmau/Models/Flashlight/Flashlight_Beam.asset";
    private const string BODY_MATERIAL_PATH = "Assets/_Denmau/Materials/Flashlight/M_FlashlightBody.mat";
    private const string BEAM_MATERIAL_PATH = "Assets/_Denmau/Materials/Flashlight/M_FlashlightBeam.mat";

    // So lieu den, vi tri, kich thuoc: giong VrFlashlightBuilder cua Test_3D, tru do sang:
    // 110 cua Test_3D nguoi dung che choi qua, giam 30% (18/12/2026) roi giam them 50% (21/12/2026)
    private const float BEAM_INTENSITY = 38.5f;
    private const float BEAM_RANGE = 30f;
    private const float BEAM_ANGLE = 50f;
    private const float BEAM_INNER_ANGLE = 18f;

    private static readonly Vector3 HAND_OFFSET = new Vector3(0f, -0.013f, -0.028f);
    // Mat kinh den: het chieu dai luoi Flashlight_Body
    private static readonly Vector3 LENS_OFFSET = new Vector3(0f, 0f, 0.135f);
    // Khong co tay cam: chieu tu ngang vai trai, lech khoi mat de con thay khoi cua vat the
    private static readonly Vector3 HEAD_OFFSET = new Vector3(-0.15f, -0.2f, 0.1f);
    private static readonly Color BEAM_COLOR = new Color(1f, 0.96f, 0.88f);

    public static string Build(Scene scene, XROrigin rig, TimeOfDayController timeOfDay, InputReader inputReader)
    {
        Transform hand = ControllerHintBuilder.FindDeep(rig.transform, ControllerHintBuilder.LEFT_CONTROLLER_NAME);
        Mesh bodyMesh = AssetDatabase.LoadAssetAtPath<Mesh>(BODY_MESH_PATH);
        Mesh beamMesh = AssetDatabase.LoadAssetAtPath<Mesh>(BEAM_MESH_PATH);
        Material bodyMaterial = AssetDatabase.LoadAssetAtPath<Material>(BODY_MATERIAL_PATH);
        Material beamMaterial = AssetDatabase.LoadAssetAtPath<Material>(BEAM_MATERIAL_PATH);
        if (hand == null || bodyMesh == null || beamMesh == null || bodyMaterial == null || beamMaterial == null)
        {
            return $"skipped, '{ControllerHintBuilder.LEFT_CONTROLLER_NAME}' or the files in Models/Flashlight and Materials/Flashlight are missing.";
        }

        Transform head = rig.Camera.transform;
        ControllerHintBuilder.DestroyChild(hand, HAND_OBJECT_NAME);
        ControllerHintBuilder.DestroyChild(head, HEAD_ANCHOR_NAME);

        Transform handObject = CreateChild(hand, HAND_OBJECT_NAME, HAND_OFFSET);
        CreateRenderer(handObject, "Body", bodyMesh, bodyMaterial);
        Transform handAnchor = CreateChild(handObject, "BeamAnchor", LENS_OFFSET);
        MeshRenderer beamGlow = CreateRenderer(handAnchor, "BeamGlow", beamMesh, beamMaterial);
        beamGlow.enabled = false;
        Light beam = CreateBeam(handAnchor);
        Transform headAnchor = CreateChild(head, HEAD_ANCHOR_NAME, HEAD_OFFSET);
        Undo.RegisterCreatedObjectUndo(handObject.gameObject, UNDO_NAME);
        Undo.RegisterCreatedObjectUndo(headAnchor.gameObject, UNDO_NAME);

        Transform root = AmbienceSetupMenu.RecreateRoot(scene, ROOT_NAME);
        SerializedObject flashlight = new SerializedObject(root.gameObject.AddComponent<VrFlashlight>());
        flashlight.FindProperty("inputReader").objectReferenceValue = inputReader;
        flashlight.FindProperty("timeOfDay").objectReferenceValue = timeOfDay;
        flashlight.FindProperty("beam").objectReferenceValue = beam;
        flashlight.FindProperty("beamGlow").objectReferenceValue = beamGlow;
        flashlight.FindProperty("handAnchor").objectReferenceValue = handAnchor;
        flashlight.FindProperty("headAnchor").objectReferenceValue = headAnchor;
        flashlight.ApplyModifiedPropertiesWithoutUndo();
        return "left hand, on by itself in the evening, left trigger (L key on PC) to switch.";
    }

    // Chi doi do sang den pin dang co trong scene, khong dung lai (dung lai thi phai chay ca menu Setup Night, Flag And Hints)
    public static string ApplyIntensity(Scene scene)
    {
        VrFlashlight flashlight = TempleTourSetupMenu.FindInScene<VrFlashlight>(scene);
        if (flashlight == null)
        {
            return "Flashlight: not found, skipped.";
        }

        Light beam = new SerializedObject(flashlight).FindProperty("beam").objectReferenceValue as Light;
        if (beam == null)
        {
            return "Flashlight: Beam not assigned, skipped.";
        }

        Undo.RecordObject(beam, UNDO_NAME);
        beam.intensity = BEAM_INTENSITY;
        return $"Flashlight: intensity {BEAM_INTENSITY:0.#}.";
    }

    private static Light CreateBeam(Transform anchor)
    {
        Light beam = CreateChild(anchor, "Beam", Vector3.zero).gameObject.AddComponent<Light>();
        beam.type = LightType.Spot;
        beam.color = BEAM_COLOR;
        beam.intensity = BEAM_INTENSITY;
        beam.range = BEAM_RANGE;
        beam.spotAngle = BEAM_ANGLE;
        beam.innerSpotAngle = BEAM_INNER_ANGLE;
        // Khong do bong: nhin tu mat gan nhu khong thay bong cua den minh cam, ma ton them 1 lan ve canh
        beam.shadows = LightShadows.None;
        beam.lightmapBakeType = LightmapBakeType.Realtime;
        beam.enabled = false;
        return beam;
    }

    private static MeshRenderer CreateRenderer(Transform parent, string objectName, Mesh mesh, Material material)
    {
        GameObject meshObject = CreateChild(parent, objectName, Vector3.zero).gameObject;
        meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = meshObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return renderer;
    }

    private static Transform CreateChild(Transform parent, string objectName, Vector3 localPosition)
    {
        Transform child = new GameObject(objectName).transform;
        child.SetParent(parent, false);
        child.localPosition = localPosition;
        return child;
    }
}
