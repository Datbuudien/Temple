using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Doi hinh be teleport tu khoi tru dac sang vong sang trong suot (shader DenMau/Environment/Teleport Pad).
// Chi thay luoi HIEN THI tren PF_TeleportPad: MeshCollider giu khoi tru cu nen tia ngam / cho dap van y nhu truoc.
// 2 vat lieu M_TeleportPad / M_TeleportPadHover giu nguyen file (TeleportPadHighlight dang tro toi), chi doi shader + thong so.
public static class TeleportPadLookMenu
{
    private const string MENU_PATH = "Tools/DenMau/Soften Teleport Pads";
    private const string UNDO_NAME = "Soften Teleport Pads";
    private const string DIALOG_TITLE = "Soften Teleport Pads";
    private const string OK_BUTTON = "OK";
    private const string PAD_PREFAB_PATH = "Assets/_Denmau/Prefabs/PF_TeleportPad.prefab";
    private const string NORMAL_MATERIAL_PATH = "Assets/_Denmau/Materials/M_TeleportPad.mat";
    private const string HOVER_MATERIAL_PATH = "Assets/_Denmau/Materials/M_TeleportPadHover.mat";
    private const string SHADER_NAME = "DenMau/Environment/Teleport Pad";
    private const string MESH_FOLDER_PARENT = "Assets/_Denmau/Models";
    private const string MESH_FOLDER_NAME = "Teleport";
    private const string MESH_FOLDER = MESH_FOLDER_PARENT + "/" + MESH_FOLDER_NAME;
    private const string MESH_PATH = MESH_FOLDER + "/TeleportPadRing.asset";
    private const string MESH_NAME = "TeleportPadRing";

    private const int SEGMENTS = 64;
    // Nang dia khoi mat dat de khong nhap nhay voi san (z-fighting)
    private const float DISC_LIFT = 0.015f;
    // Vien thap: du thay be o xa ma khong thanh "cuc to"
    private const float WALL_HEIGHT = 0.18f;

    private const string COLOR = "_Color";
    private const string RADIUS = "_Radius";
    private const string RIM_ALPHA = "_RimAlpha";
    private const string RIM_WIDTH = "_RimWidth";
    private const string FILL_ALPHA = "_FillAlpha";
    private const string WALL_ALPHA = "_WallAlpha";
    private const string RIPPLE_ALPHA = "_RippleAlpha";
    private const string RIPPLE_PERIOD = "_RipplePeriod";
    private const string PULSE_AMOUNT = "_PulseAmount";
    private const string PULSE_PERIOD = "_PulsePeriod";
    private const string ADDITIVE = "_Additive";

    // Binh thuong: xanh nhat, nhip tho cham. Tro vao: vang am, sang hon, nhip nhanh (cung mau nhan vang cua menu)
    private static readonly Color NORMAL_COLOR = new Color(0.3f, 0.8f, 1f, 1f);
    private static readonly Color HOVER_COLOR = new Color(1f, 0.74f, 0.32f, 1f);

    [MenuItem(MENU_PATH)]
    private static void Run()
    {
        EditorUtility.DisplayDialog(DIALOG_TITLE, Apply(), OK_BUTTON);
    }

    private static string Apply()
    {
        Shader shader = Shader.Find(SHADER_NAME);
        Material normal = AssetDatabase.LoadAssetAtPath<Material>(NORMAL_MATERIAL_PATH);
        Material hover = AssetDatabase.LoadAssetAtPath<Material>(HOVER_MATERIAL_PATH);
        if (shader == null || normal == null || hover == null || AssetDatabase.LoadAssetAtPath<GameObject>(PAD_PREFAB_PATH) == null)
        {
            return $"Nothing changed. Needed: shader '{SHADER_NAME}', {NORMAL_MATERIAL_PATH}, {HOVER_MATERIAL_PATH}, {PAD_PREFAB_PATH}.";
        }

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PAD_PREFAB_PATH);
        try
        {
            MeshRenderer padRenderer = FindPadRenderer(prefabRoot, normal, hover);
            MeshCollider padCollider = padRenderer != null ? padRenderer.GetComponent<MeshCollider>() : null;
            if (padCollider == null || padCollider.sharedMesh == null)
            {
                return $"Nothing changed. {PAD_PREFAB_PATH} has no renderer using M_TeleportPad next to a MeshCollider.";
            }

            Transform visual = padRenderer.transform;
            float localRadius = Mathf.Max(padCollider.sharedMesh.bounds.extents.x, padCollider.sharedMesh.bounds.extents.z);
            Mesh ring = SaveMesh(BuildRingMesh(visual, prefabRoot.transform, localRadius));

            padRenderer.GetComponent<MeshFilter>().sharedMesh = ring;
            ConfigureRenderer(padRenderer);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, PAD_PREFAB_PATH);

            ApplyMaterial(normal, shader, localRadius, false);
            ApplyMaterial(hover, shader, localRadius, true);
            AssetDatabase.SaveAssets();

            int fixedInScene = FixScenePads(ring, normal, hover);
            return $"Teleport pads now use '{SHADER_NAME}' (radius {localRadius * visual.lossyScale.x:0.00} m). "
                + $"Collider kept. {fixedInScene} scene pad(s) had their own mesh and were updated."
                + (fixedInScene > 0 ? " Save the scene (Ctrl+S)." : string.Empty);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static MeshRenderer FindPadRenderer(GameObject root, Material normal, Material hover)
    {
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer.sharedMaterial == normal || renderer.sharedMaterial == hover)
            {
                return renderer;
            }
        }

        return null;
    }

    // Dinh tinh trong khong gian cua Visuals (thuong bi dep Y = 0.25) nhung kich thuoc tinh theo met that so voi goc be (= mat dat)
    private static Mesh BuildRingMesh(Transform visual, Transform padRoot, float localRadius)
    {
        Vector3 discCenter = visual.InverseTransformPoint(padRoot.TransformPoint(Vector3.up * DISC_LIFT));
        float discY = discCenter.y;
        float topY = visual.InverseTransformPoint(padRoot.TransformPoint(Vector3.up * (DISC_LIFT + WALL_HEIGHT))).y;

        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        // Dia: tam + 1 vong mep (ban kinh tinh lai trong shader tu toa do nen 1 vong la du tron)
        vertices.Add(new Vector3(0f, discY, 0f));
        uvs.Add(Vector2.zero);
        for (int i = 0; i < SEGMENTS; i++)
        {
            vertices.Add(GetRimPoint(i, localRadius, discY));
            uvs.Add(Vector2.zero);
        }

        for (int i = 0; i < SEGMENTS; i++)
        {
            int next = (i + 1) % SEGMENTS;
            triangles.Add(0);
            triangles.Add(1 + next);
            triangles.Add(1 + i);
        }

        // Vien: uv.x = 1 danh dau la vien, uv.y = do cao 0..1 (shader cho mo dan len tren)
        int wallStart = vertices.Count;
        for (int i = 0; i <= SEGMENTS; i++)
        {
            vertices.Add(GetRimPoint(i % SEGMENTS, localRadius, discY));
            uvs.Add(new Vector2(1f, 0f));
            vertices.Add(GetRimPoint(i % SEGMENTS, localRadius, topY));
            uvs.Add(new Vector2(1f, 1f));
        }

        for (int i = 0; i < SEGMENTS; i++)
        {
            int bottom = wallStart + i * 2;
            triangles.Add(bottom);
            triangles.Add(bottom + 1);
            triangles.Add(bottom + 3);
            triangles.Add(bottom);
            triangles.Add(bottom + 3);
            triangles.Add(bottom + 2);
        }

        Mesh mesh = new Mesh { name = MESH_NAME };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.UploadMeshData(false);
        return mesh;
    }

    private static Vector3 GetRimPoint(int index, float radius, float y)
    {
        float angle = index * Mathf.PI * 2f / SEGMENTS;
        return new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
    }

    // Ghi de vao asset cu (neu co) de giu GUID: prefab / scene dang tro toi khong mat tham chieu
    private static Mesh SaveMesh(Mesh mesh)
    {
        if (!AssetDatabase.IsValidFolder(MESH_FOLDER))
        {
            AssetDatabase.CreateFolder(MESH_FOLDER_PARENT, MESH_FOLDER_NAME);
        }

        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, MESH_PATH);
            return mesh;
        }

        EditorUtility.CopySerialized(mesh, existing);
        Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static void ConfigureRenderer(MeshRenderer renderer)
    {
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private static void ApplyMaterial(Material material, Shader shader, float localRadius, bool isHover)
    {
        Undo.RecordObject(material, UNDO_NAME);
        material.shader = shader;
        // Bo keyword sot lai tu URP Lit
        material.shaderKeywords = new string[0];
        material.renderQueue = -1;
        material.SetColor(COLOR, isHover ? HOVER_COLOR : NORMAL_COLOR);
        material.SetFloat(RADIUS, localRadius);
        material.SetFloat(RIM_ALPHA, isHover ? 1f : 0.75f);
        material.SetFloat(RIM_WIDTH, isHover ? 0.18f : 0.14f);
        material.SetFloat(FILL_ALPHA, isHover ? 0.22f : 0.07f);
        material.SetFloat(WALL_ALPHA, isHover ? 0.55f : 0.3f);
        material.SetFloat(RIPPLE_ALPHA, isHover ? 0.6f : 0.4f);
        material.SetFloat(RIPPLE_PERIOD, isHover ? 1.1f : 2.4f);
        material.SetFloat(PULSE_AMOUNT, isHover ? 0.15f : 0.35f);
        material.SetFloat(PULSE_PERIOD, isHover ? 1.1f : 2.4f);
        material.SetFloat(ADDITIVE, 0.35f);
        EditorUtility.SetDirty(material);
    }

    // Be nao tren scene tu ghi de luoi rieng thi gan lai luoi moi (be binh thuong an theo prefab, khong can dong toi)
    private static int FixScenePads(Mesh ring, Material normal, Material hover)
    {
        int count = 0;
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.sharedMaterial != normal && renderer.sharedMaterial != hover)
                {
                    continue;
                }

                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == ring)
                {
                    continue;
                }

                Undo.RecordObject(filter, UNDO_NAME);
                filter.sharedMesh = ring;
                Undo.RecordObject(renderer, UNDO_NAME);
                ConfigureRenderer(renderer);
                count++;
            }
        }

        if (count > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        return count;
    }
}
