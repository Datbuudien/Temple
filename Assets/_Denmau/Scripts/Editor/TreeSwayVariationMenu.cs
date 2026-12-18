using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tinh nhip gio rieng cho tung cay trong DENMAU va gan vao TreeSwayVariation (root TreeSway).
// 1 cay = cac nhom LOD dung shader gio co tam cai nay nam trong tan cai kia (than va tan la co the la 2 object rieng):
// ca nhom chung 1 so thi than, la, moi muc LOD van lech y het nhau, khong bi tach roi.
// Chay lai an toan. Thay / import lai model hay chay Setup LOD And Wind thi chay lai
public static class TreeSwayVariationMenu
{
    private const string MENU_SETUP = "Tools/DenMau/Vary Tree Sway";
    private const string DIALOG_TITLE = "Vary Tree Sway";
    private const string DIALOG_OK = "OK";
    private const string ROOT_NAME = "TreeSway";
    private const string WIND_SHADER_NAME = "DenMau/Environment/Wind Foliage";

    // Phai khop GetTreeSway trong WindFoliage.shader
    private const float DATA_UNIT = 0.05f;
    private const int BASE_OFFSET = 2048;
    private const int PHASE_STEPS = 256;
    private const int FIELD_MAX = 4095;
    private const int HEIGHT_SHIFT = 8;
    private const int BASE_SHIFT = 20;

    // So bat ky de bam vi tri cay ra pha 0..1: chay lai menu van ra cung pha
    private const float HASH_X = 12.9898f;
    private const float HASH_Z = 78.233f;
    private const float HASH_SCALE = 43758.5453f;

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
        if (grounds == null)
        {
            return "Nothing changed. Open the VrMain scene (needs DENMAU).";
        }

        List<List<MeshRenderer>> plants = FindPlants(grounds);
        if (plants.Count == 0)
        {
            return "Nothing changed. No plants use the Wind Foliage shader: run Setup LOD And Wind first.";
        }

        List<Bounds> plantBounds = new List<Bounds>();
        foreach (List<MeshRenderer> plant in plants)
        {
            plantBounds.Add(GetBounds(plant));
        }

        int[] treeOf = GroupIntoTrees(plantBounds);
        Dictionary<int, Bounds> treeBounds = new Dictionary<int, Bounds>();
        for (int i = 0; i < plants.Count; i++)
        {
            int tree = treeOf[i];
            if (treeBounds.TryGetValue(tree, out Bounds bounds))
            {
                bounds.Encapsulate(plantBounds[i]);
                treeBounds[tree] = bounds;
            }
            else
            {
                treeBounds.Add(tree, plantBounds[i]);
            }
        }

        List<MeshRenderer> renderers = new List<MeshRenderer>();
        List<uint> data = new List<uint>();
        for (int i = 0; i < plants.Count; i++)
        {
            uint packed = Pack(treeBounds[treeOf[i]]);
            foreach (MeshRenderer renderer in plants[i])
            {
                renderers.Add(renderer);
                data.Add(packed);
            }
        }

        Transform root = AmbienceSetupMenu.RecreateRoot(scene, ROOT_NAME);
        TreeSwayVariation variation = Undo.AddComponent<TreeSwayVariation>(root.gameObject);
        SerializedObject serialized = new SerializedObject(variation);
        AmbienceSetupMenu.AssignArray(serialized, "treeRenderers", renderers);
        SerializedProperty dataProperty = serialized.FindProperty("swayData");
        dataProperty.arraySize = data.Count;
        for (int i = 0; i < data.Count; i++)
        {
            dataProperty.GetArrayElementAtIndex(i).uintValue = data[i];
        }

        serialized.ApplyModifiedProperties();
        // Xem truoc ngay trong Scene view; mo lai scene thi mat (Unity khong luu), vao Play se dat lai
        variation.Apply();
        EditorSceneManager.MarkSceneDirty(scene);
        return $"{treeBounds.Count} trees ({plants.Count} LOD groups, {renderers.Count} renderers) now sway at their own pace: " +
            "big trees slower and wider, small ones quicker and tighter.";
    }

    // Giong cach FoliageWindBuilder chon cay: moi object cha co cac con la cac muc LOD, co dung shader gio
    private static List<List<MeshRenderer>> FindPlants(GameObject grounds)
    {
        List<List<MeshRenderer>> plants = new List<List<MeshRenderer>>();
        HashSet<MeshRenderer> taken = new HashSet<MeshRenderer>();
        foreach (Transform parent in grounds.GetComponentsInChildren<Transform>(true))
        {
            List<MeshRenderer> levels = LodGroupBuilder.FindLevels(parent);
            if (levels.Count == 0 || !UsesWind(levels) || taken.Contains(levels[0]))
            {
                continue;
            }

            foreach (MeshRenderer level in levels)
            {
                taken.Add(level);
            }

            plants.Add(levels);
        }

        return plants;
    }

    private static bool UsesWind(List<MeshRenderer> renderers)
    {
        foreach (MeshRenderer renderer in renderers)
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material != null && material.shader.name == WIND_SHADER_NAME)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static Bounds GetBounds(List<MeshRenderer> renderers)
    {
        Bounds bounds = renderers[0].bounds;
        foreach (MeshRenderer renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }

        return bounds;
    }

    // Gop cac nhom LOD cung 1 cay: tam (XZ) cua nhom nay nam trong khung (XZ) cua nhom kia. Tra ve ma cay cua tung nhom
    private static int[] GroupIntoTrees(List<Bounds> plantBounds)
    {
        int[] parent = new int[plantBounds.Count];
        for (int i = 0; i < parent.Length; i++)
        {
            parent[i] = i;
        }

        for (int i = 0; i < plantBounds.Count; i++)
        {
            for (int j = i + 1; j < plantBounds.Count; j++)
            {
                if (ContainsCenterXZ(plantBounds[i], plantBounds[j]) || ContainsCenterXZ(plantBounds[j], plantBounds[i]))
                {
                    parent[FindTree(parent, i)] = FindTree(parent, j);
                }
            }
        }

        for (int i = 0; i < parent.Length; i++)
        {
            parent[i] = FindTree(parent, i);
        }

        return parent;
    }

    private static int FindTree(int[] parent, int index)
    {
        while (parent[index] != index)
        {
            parent[index] = parent[parent[index]];
            index = parent[index];
        }

        return index;
    }

    private static bool ContainsCenterXZ(Bounds outer, Bounds inner)
    {
        Vector3 center = inner.center;
        return center.x >= outer.min.x && center.x <= outer.max.x && center.z >= outer.min.z && center.z <= outer.max.z;
    }

    private static uint Pack(Bounds tree)
    {
        float hash = Mathf.Sin(tree.center.x * HASH_X + tree.center.z * HASH_Z) * HASH_SCALE;
        int phase = Mathf.Clamp(Mathf.FloorToInt((hash - Mathf.Floor(hash)) * PHASE_STEPS), 0, PHASE_STEPS - 1);
        int height = Mathf.Clamp(Mathf.RoundToInt(tree.size.y / DATA_UNIT), 1, FIELD_MAX);
        int groundY = Mathf.Clamp(Mathf.RoundToInt(tree.min.y / DATA_UNIT) + BASE_OFFSET, 0, FIELD_MAX);
        return (uint)phase | ((uint)height << HEIGHT_SHIFT) | ((uint)groundY << BASE_SHIFT);
    }
}
