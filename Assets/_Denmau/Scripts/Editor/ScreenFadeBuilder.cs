using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Dung qua cau den con cua camera cho ScreenFader (mo den khi qua cong). Them con vao prefab instance cua rig tren scene,
// khong sua prefab trong Assets/Samples. Chay lai an toan: object da co thi dung lai, chi gan lai mesh / vat lieu
public static class ScreenFadeBuilder
{
    private const string UNDO_NAME = "Build Screen Fade";
    private const string OBJECT_NAME = "ScreenFade";
    private const string SHADER_NAME = "DenMau/UI/Screen Fade";
    private const string MATERIALS_FOLDER = "Assets/_Denmau/Materials";
    private const string MATERIAL_PATH = MATERIALS_FOLDER + "/M_ScreenFade.mat";
    // Ban kinh 0.2 m: xa hon near clip (0.05 m) de khong bi cat, gan hon tay cam / menu de che duoc het
    private const float SPHERE_DIAMETER = 0.4f;
    private const string FADE_RENDERER_PROPERTY = "fadeRenderer";

    public static ScreenFader Build(Camera camera)
    {
        Material material = GetOrCreateMaterial();
        if (material == null)
        {
            return null;
        }

        Transform fadeTransform = camera.transform.Find(OBJECT_NAME);
        GameObject fadeObject = fadeTransform != null ? fadeTransform.gameObject : CreateObject(camera.transform);
        Undo.RecordObject(fadeObject.transform, UNDO_NAME);
        fadeObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        fadeObject.transform.localScale = Vector3.one * SPHERE_DIAMETER;
        fadeObject.layer = camera.gameObject.layer;

        MeshRenderer renderer = fadeObject.GetComponent<MeshRenderer>();
        Undo.RecordObject(renderer, UNDO_NAME);
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        // ScreenFader tu bat khi can: tat san de Editor / frame dau khong thay qua cau
        renderer.enabled = false;

        ScreenFader fader = fadeObject.GetComponent<ScreenFader>();
        if (fader == null)
        {
            fader = Undo.AddComponent<ScreenFader>(fadeObject);
        }

        SerializedObject serialized = new SerializedObject(fader);
        serialized.FindProperty(FADE_RENDERER_PROPERTY).objectReferenceValue = renderer;
        serialized.ApplyModifiedProperties();
        return fader;
    }

    private static GameObject CreateObject(Transform parent)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = OBJECT_NAME;
        // Khong can va cham: collider o dau nguoi choi se chan tia teleport
        Object.DestroyImmediate(sphere.GetComponent<Collider>());
        sphere.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(sphere, UNDO_NAME);
        return sphere;
    }

    private static Material GetOrCreateMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (material != null)
        {
            return material;
        }

        Shader shader = Shader.Find(SHADER_NAME);
        if (shader == null)
        {
            return null;
        }

        material = new Material(shader);
        AssetDatabase.CreateAsset(material, MATERIAL_PATH);
        return material;
    }
}
