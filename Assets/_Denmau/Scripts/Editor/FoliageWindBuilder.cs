using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Doi vat lieu cay trong khuon vien (shader glTF) sang Wind Foliage de cay dung dua. Giu nguyen anh va mau goc.
// La goc la trong suot (Blend), doi sang cat theo alpha: khong con bi sai thu tu truoc sau, bong do dung hinh la.
// Than cay cung phai doi: than va la nghieng theo cung 1 cong thuc thi moi khong roi nhau
public static class FoliageWindBuilder
{
    private const string UNDO_NAME = "Build Foliage Wind";
    private const string SHADER_NAME = "DenMau/Environment/Wind Foliage";
    private const string MATERIAL_FOLDER = "Assets/_Denmau/Materials/Foliage";
    private const string GLTF_TEXTURE = "baseColorTexture";
    private const string GLTF_COLOR = "baseColorFactor";
    private const string KEYWORD_ALPHA_TEST = "_ALPHATEST_ON";
    // Do tren DENMAU: cay va chau hoa >= 0.41, nha / cong / tuong <= 0.27
    private const float MIN_PLANT_SHARE = 0.4f;
    // Tham la rung nam sat dat khong phai cay
    private const float MIN_PLANT_HEIGHT = 0.5f;
    // Chau, bon dat thap hon muc nay thi gio khong lay duoc -> giu vat lieu goc
    private const float MIN_TRUNK_TOP = 1.5f;
    private const float LEAF_CUTOFF = 0.4f;
    // 1.8 cm lam canh nam chung vat lieu voi la uon nhu ran (nguoi dung che); 0.6 cm chi con la lap lanh
    private const float LEAF_FLUTTER = 0.006f;
    // "than" = than cay: vat lieu cat alpha ten co chu nay chua ca than go (THANLA, thanco...) -> khong rung la
    private const string TRUNK_NAME_PART = "than";
    private const float LEAF_TRANSLUCENCY = 0.35f;

    public static string Build(GameObject grounds)
    {
        Shader shader = Shader.Find(SHADER_NAME);
        if (shader == null)
        {
            return $"skipped, shader '{SHADER_NAME}' not found.";
        }

        Directory.CreateDirectory(MATERIAL_FOLDER);
        Dictionary<Material, Material> converted = new Dictionary<Material, Material>();
        HashSet<string> usedPaths = new HashSet<string>();
        int plantCount = 0;
        foreach (Transform parent in grounds.GetComponentsInChildren<Transform>(true))
        {
            List<MeshRenderer> levels = LodGroupBuilder.FindLevels(parent);
            if (levels.Count == 0 || !IsPlant(levels[0]))
            {
                continue;
            }

            foreach (MeshRenderer renderer in levels)
            {
                ConvertRenderer(renderer, shader, converted, usedPaths);
            }

            plantCount++;
        }

        AssetDatabase.SaveAssets();
        return $"{plantCount} plants sway, {converted.Count} materials converted.";
    }

    private static bool IsPlant(MeshRenderer renderer)
    {
        // Da doi vat lieu o lan chay truoc
        foreach (Material material in renderer.sharedMaterials)
        {
            if (material != null && material.shader.name == SHADER_NAME)
            {
                return true;
            }
        }

        return renderer.bounds.size.y >= MIN_PLANT_HEIGHT && TempleColliderBuilder.GetSeeThroughShare(renderer) >= MIN_PLANT_SHARE;
    }

    private static void ConvertRenderer(MeshRenderer renderer, Shader shader, Dictionary<Material, Material> converted, HashSet<string> usedPaths)
    {
        Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        Material[] materials = renderer.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < materials.Length && i < mesh.subMeshCount; i++)
        {
            Material source = materials[i];
            if (source == null || source.shader == shader || !source.HasProperty(GLTF_TEXTURE))
            {
                continue;
            }

            bool isLeaf = source.renderQueue >= (int)RenderQueue.AlphaTest;
            if (!isLeaf && GetTop(renderer, mesh.GetSubMesh(i).bounds) < MIN_TRUNK_TOP)
            {
                continue;
            }

            if (!converted.TryGetValue(source, out Material target))
            {
                target = Convert(source, shader, isLeaf, usedPaths);
                converted.Add(source, target);
            }

            materials[i] = target;
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        Undo.RecordObject(renderer, UNDO_NAME);
        renderer.sharedMaterials = materials;
        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
    }

    // Diem cao nhat cua 1 phan mesh, toa do the gioi (mesh xuat tu Blender co the bi xoay truc)
    private static float GetTop(Renderer renderer, Bounds local)
    {
        Matrix4x4 matrix = renderer.transform.localToWorldMatrix;
        Vector3 extents = local.extents;
        float reach = Mathf.Abs(matrix.m10) * extents.x + Mathf.Abs(matrix.m11) * extents.y + Mathf.Abs(matrix.m12) * extents.z;
        return matrix.MultiplyPoint3x4(local.center).y + reach;
    }

    private static Material Convert(Material source, Shader shader, bool isLeaf, HashSet<string> usedPaths)
    {
        string path = CreatePath(source.name, usedPaths);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = shader;
        material.SetTexture("_BaseMap", source.GetTexture(GLTF_TEXTURE));
        material.SetColor("_BaseColor", source.GetColor(GLTF_COLOR));
        material.SetFloat("_Cutoff", LEAF_CUTOFF);
        material.SetFloat("_AlphaClip", isLeaf ? 1f : 0f);
        material.SetFloat("_Cull", (float)(isLeaf ? CullMode.Off : CullMode.Back));
        bool hasTrunk = source.name.IndexOf(TRUNK_NAME_PART, System.StringComparison.OrdinalIgnoreCase) >= 0;
        material.SetFloat("_Flutter", isLeaf && !hasTrunk ? LEAF_FLUTTER : 0f);
        material.SetFloat("_Translucency", isLeaf ? LEAF_TRANSLUCENCY : 0f);
        material.renderQueue = (int)(isLeaf ? RenderQueue.AlphaTest : RenderQueue.Geometry);
        if (isLeaf)
        {
            material.EnableKeyword(KEYWORD_ALPHA_TEST);
        }
        else
        {
            material.DisableKeyword(KEYWORD_ALPHA_TEST);
        }

        EditorUtility.SetDirty(material);
        return material;
    }

    private static string CreatePath(string materialName, HashSet<string> usedPaths)
    {
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            materialName = materialName.Replace(invalid, '_');
        }

        string path = $"{MATERIAL_FOLDER}/{materialName}_Wind.mat";
        // Hai vat lieu khac nhau nhung trung ten (khong phan biet hoa thuong tren Windows)
        for (int i = 2; !usedPaths.Add(path.ToLowerInvariant()); i++)
        {
            path = $"{MATERIAL_FOLDER}/{materialName}_{i}_Wind.mat";
        }

        return path;
    }
}
