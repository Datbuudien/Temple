using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Treo la co bay cua Test_3D (3 x 2 m, cung luoi, anh, vat lieu) len cot co CotCo cua model.
// La co cung trong model gop chung mesh voi cot va be -> khong xoa duoc, chi tat ve phan vat lieu cua no.
// Chay lai = dung lai, khong sinh trung
public static class FlagWindBuilder
{
    private const string UNDO_NAME = "Build Flag Wind";
    private const string ROOT_NAME = "WindDetails";
    private const string FLAG_NAME = "Flag";
    private const string FLAG_POLE_NAME = "CotCo";
    private const string MODEL_FLAG_MATERIAL = "Material_97";
    private const string CLOTH_MESH_PATH = "Assets/_Denmau/Models/Wind/Flag_Cloth.asset";
    private const string CLOTH_MATERIAL_PATH = "Assets/_Denmau/Materials/Wind/M_Flag.mat";
    private const string HIDDEN_MATERIAL_PATH = "Assets/_Denmau/Materials/Wind/M_ModelFlagHidden.mat";

    // Tat ca pass cua shader Wind Flag
    private static readonly string[] SHADER_PASSES = { "UniversalForward", "ShadowCaster", "DepthOnly" };
    // Khop WIND_DIRECTION trong WindCommon.hlsl
    private static readonly Vector3 WIND = new Vector3(0.94f, 0f, 0.34f);

    public static string Build(Scene scene, GameObject grounds)
    {
        Transform pole = ControllerHintBuilder.FindDeep(grounds.transform, FLAG_POLE_NAME);
        Mesh cloth = AssetDatabase.LoadAssetAtPath<Mesh>(CLOTH_MESH_PATH);
        Material clothMaterial = AssetDatabase.LoadAssetAtPath<Material>(CLOTH_MATERIAL_PATH);
        if (pole == null || cloth == null || clothMaterial == null)
        {
            return $"skipped, '{FLAG_POLE_NAME}', {CLOTH_MESH_PATH} or {CLOTH_MATERIAL_PATH} not found.";
        }

        if (!HideModelFlag(pole, clothMaterial.shader, out Vector3 topCorner))
        {
            return $"skipped, no flag material '{MODEL_FLAG_MATERIAL}' under '{FLAG_POLE_NAME}'.";
        }

        Transform root = AmbienceSetupMenu.RecreateRoot(scene, ROOT_NAME);

        GameObject flag = new GameObject(FLAG_NAME);
        flag.transform.SetParent(root, false);
        // Truc x cua luoi = huong gio (dau co bay theo gio)
        flag.transform.SetPositionAndRotation(topCorner, Quaternion.LookRotation(Vector3.Cross(WIND, Vector3.up), Vector3.up));
        flag.AddComponent<MeshFilter>().sharedMesh = cloth;
        MeshRenderer renderer = flag.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = clothMaterial;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return $"waving on '{FLAG_POLE_NAME}', lit by the night lamps (NightLights).";
    }

    // topCorner: goc tren sat cot cua la co goc, cho treo la co moi
    private static bool HideModelFlag(Transform pole, Shader shader, out Vector3 topCorner)
    {
        topCorner = Vector3.zero;
        Material hidden = LoadOrCreateHiddenMaterial(shader);
        bool found = false;
        foreach (MeshRenderer renderer in pole.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null || (materials[i] != hidden && materials[i].name != MODEL_FLAG_MATERIAL))
                {
                    continue;
                }

                if (!found)
                {
                    topCorner = FindTopCorner(renderer, i);
                    found = true;
                }

                materials[i] = hidden;
            }

            Undo.RecordObject(renderer, UNDO_NAME);
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        return found;
    }

    private static Material LoadOrCreateHiddenMaterial(Shader shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(HIDDEN_MATERIAL_PATH);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, HIDDEN_MATERIAL_PATH);
        }

        foreach (string pass in SHADER_PASSES)
        {
            material.SetShaderPassEnabled(pass, false);
        }

        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    // Anh co trong model trai deu UV 0..1, u = 0 la mep sat cot
    private static Vector3 FindTopCorner(MeshRenderer renderer, int subMesh)
    {
        Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        Vector3[] vertices = mesh.vertices;
        Vector2[] uvs = mesh.uv;
        int[] triangles = mesh.GetTriangles(subMesh);
        Vector3 cornerA = renderer.transform.TransformPoint(FindNearest(vertices, uvs, triangles, Vector2.zero));
        Vector3 cornerB = renderer.transform.TransformPoint(FindNearest(vertices, uvs, triangles, Vector2.up));
        return cornerA.y > cornerB.y ? cornerA : cornerB;
    }

    private static Vector3 FindNearest(Vector3[] vertices, Vector2[] uvs, IReadOnlyList<int> triangles, Vector2 uv)
    {
        Vector3 found = Vector3.zero;
        float nearest = float.MaxValue;
        foreach (int index in triangles)
        {
            float distance = (uvs[index] - uv).sqrMagnitude;
            if (distance < nearest)
            {
                nearest = distance;
                found = vertices[index];
            }
        }

        return found;
    }
}
