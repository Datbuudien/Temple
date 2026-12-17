using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Chay sau khi doi model sang .gltf + anh roi (Tools/externalize-glb.js) va Unity import xong. Chay lai an toan.
// 1. Sua cai dat import anh neu anh vao truoc khi co ModelTextureImportRules
// 2. Noi lai anh cho vat lieu cay gio: chung tro vao anh nhung trong .glb cu, nay da mat
// 3. Giu luoi LOD goc cua model (tra lai ban da giam truoc day) va nguong chuyen LOD xa: nguoi dung che o xa vo hinh
// 4. Dung lai collider tren muc LOD tho nhat (sau buoc 3 de dung dung luoi goc)
// 5. Danh dau Batching Static de Unity gop luoi cung vat lieu khi build (bot lenh ve)
public static class ModelOptimizationMenu
{
    private const string MENU_FINISH = "Tools/DenMau/Finish Model Optimization";
    private const string DIALOG_TITLE = "Finish Model Optimization";
    private const string DIALOG_OK = "OK";
    private const string UNDO_NAME = "Finish Model Optimization";
    private const string LOG_PREFIX = "[ModelOptimization]";

    private const string FOLIAGE_FOLDER = "Assets/_Denmau/Materials/Foliage";
    private const string WIND_SUFFIX = "_Wind";
    private const string WIND_TEXTURE = "_BaseMap";
    private const string GLTF_TEXTURE = "baseColorTexture";
    // FoliageWindBuilder them "_2", "_3"... khi 2 vat lieu trung ten
    private static readonly Regex DUPLICATE_SUFFIX = new Regex(@"_\d+$");

    [MenuItem(MENU_FINISH)]
    private static void FinishFromMenu()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Stop Play Mode first.", DIALOG_OK);
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        GameObject grounds = TempleTourSetupMenu.FindGrounds(scene);
        GameObject temple = TempleTourSetupMenu.FindTemple(scene);
        if (grounds == null || temple == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Open VrMain: DENMAU and den_chinh_den_mau are needed.", DIALOG_OK);
            return;
        }

        StringBuilder report = new StringBuilder();
        report.AppendLine($"Textures: {ModelTextureImportRules.FixAll()} re-imported with Quest settings.");
        report.AppendLine($"Foliage: {RelinkFoliage(grounds, temple)}");
        foreach (GameObject model in new[] { grounds, temple })
        {
            report.AppendLine($"{model.name} LOD: {LodSimplifier.Revert(model)}; {LodGroupBuilder.ApplyScreenHeights(model)}.");
            report.AppendLine($"{model.name} colliders: {TempleColliderBuilder.Rebuild(model)}.");
            report.AppendLine($"{model.name} static: {MarkBatchingStatic(model)} objects marked Batching Static.");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        report.AppendLine("Press Ctrl+S to save the scene.");
#if UNITY_EDITOR
        Debug.Log($"{LOG_PREFIX}\n{report}");
#endif
        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{report}\n(Full report in the Console.)", DIALOG_OK);
    }

    private static string RelinkFoliage(params GameObject[] models)
    {
        Dictionary<string, Material> sources = new Dictionary<string, Material>();
        foreach (GameObject model in models)
        {
            string modelPath = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromOriginalSource(model));
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(modelPath))
            {
                if (asset is Material material && !sources.ContainsKey(material.name))
                {
                    sources.Add(material.name, material);
                }
            }
        }

        int relinked = 0;
        int missing = 0;
        int colorOnly = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { FOLIAGE_FOLDER }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material wind = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (wind == null || !wind.HasProperty(WIND_TEXTURE) || wind.GetTexture(WIND_TEXTURE) != null)
            {
                continue;
            }

            Material source = FindSource(sources, Path.GetFileNameWithoutExtension(path));
            if (source == null || !source.HasProperty(GLTF_TEXTURE))
            {
                missing++;
                continue;
            }

            // Vat lieu goc chi co mau (la, than cay LOD3): ban gio von khong co anh, khong phai loi
            if (source.GetTexture(GLTF_TEXTURE) == null)
            {
                colorOnly++;
                continue;
            }

            wind.SetTexture(WIND_TEXTURE, source.GetTexture(GLTF_TEXTURE));
            EditorUtility.SetDirty(wind);
            relinked++;
        }

        return $"{relinked} wind materials re-linked to their texture, {colorOnly} are color-only (no texture), {missing} source not found.";
    }

    private static Material FindSource(Dictionary<string, Material> sources, string windFileName)
    {
        if (!windFileName.EndsWith(WIND_SUFFIX))
        {
            return null;
        }

        string name = windFileName.Substring(0, windFileName.Length - WIND_SUFFIX.Length);
        if (sources.TryGetValue(name, out Material source))
        {
            return source;
        }

        // Ten goc co the tu ket thuc bang _so (vd. "branches.011_85465354") nen chi bo hau to khi ten day du khong khop
        sources.TryGetValue(DUPLICATE_SUFFIX.Replace(name, string.Empty), out source);
        return source;
    }

    private static int MarkBatchingStatic(GameObject model)
    {
        int marked = 0;
        foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            GameObject target = renderer.gameObject;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(target);
            if ((flags & StaticEditorFlags.BatchingStatic) != 0)
            {
                continue;
            }

            Undo.RecordObject(target, UNDO_NAME);
            GameObjectUtility.SetStaticEditorFlags(target, flags | StaticEditorFlags.BatchingStatic);
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            marked++;
        }

        return marked;
    }
}
