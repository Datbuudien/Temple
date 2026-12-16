using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Model .glb chua san 2-4 ban chi tiet cua moi vat nhung khong co LODGroup -> moi ban hien chong len nhau cung luc.
// Moi object cha = 1 vat, cac con cung kich thuoc = cac ban LOD cua no. Gan LODGroup de chi hien 1 ban theo khoang cach
public static class LodGroupBuilder
{
    private const string UNDO_NAME = "Build LOD Groups";
    private const string HELPER_PREFIX = "Collider";
    private const int MAX_LEVELS = 4;
    // Ten khong ghi so LOD (Cube.003...): xep sau cac ban co ghi
    private const int UNKNOWN_LEVEL = 9;
    private const float MAX_CENTER_OFFSET = 0.15f;
    private const float MAX_SIZE_DIFFERENCE = 0.25f;
    // Ten da ghi ro 2 so LOD khac nhau thi chap nhan lech nhieu hon (hon non bo: ban LOD0 cao hon han cac ban sau)
    private const float MAX_NAMED_SIZE_DIFFERENCE = 0.4f;
    private static readonly Regex LOD_NUMBER = new Regex(@"lod\.?(\d)", RegexOptions.IgnoreCase);

    // Chieu cao vat tren man hinh (0-1) de con giu ban do; duoi muc cuoi thi an han (vat nho o xa).
    // Trong den nguoi xem dung sat ban tho nen nguong thap: lo hoa 0.35 m van net trong tam 1 m
    private static readonly float[] SCREEN_HEIGHTS = { 0.2f, 0.08f, 0.025f };
    private const float CULL_HEIGHT = 0.007f;

    public static string Build(GameObject root)
    {
        int groupCount = 0;
        int rendererCount = 0;
        foreach (Transform parent in root.GetComponentsInChildren<Transform>(true))
        {
            List<MeshRenderer> levels = FindLevels(parent);
            if (levels.Count < 2)
            {
                continue;
            }

            LODGroup group = parent.GetComponent<LODGroup>();
            if (group == null)
            {
                group = Undo.AddComponent<LODGroup>(parent.gameObject);
            }

            Undo.RecordObject(group, UNDO_NAME);
            group.SetLODs(CreateLods(levels, FindExtraParts(parent, levels)));
            group.RecalculateBounds();
            PrefabUtility.RecordPrefabInstancePropertyModifications(group);
            groupCount++;
            rendererCount += levels.Count;
        }

        return $"{groupCount} LOD groups from {rendererCount} overlapping meshes";
    }

    // Cac ban LOD cua 1 vat, net nhat truoc. Rong neu object nay khong phai 1 vat nhieu LOD
    public static List<MeshRenderer> FindLevels(Transform parent)
    {
        List<MeshRenderer> candidates = GetChildRenderers(parent);
        if (candidates.Count < 2)
        {
            return new List<MeshRenderer>();
        }

        candidates.Sort(CompareDetail);
        MeshRenderer reference = candidates[0];
        List<MeshRenderer> levels = new List<MeshRenderer>();
        foreach (MeshRenderer candidate in candidates)
        {
            if (levels.Count < MAX_LEVELS && IsSameObject(reference, candidate))
            {
                levels.Add(candidate);
            }
        }

        return levels;
    }

    private static List<MeshRenderer> GetChildRenderers(Transform parent)
    {
        List<MeshRenderer> renderers = new List<MeshRenderer>();
        foreach (Transform child in parent)
        {
            MeshRenderer renderer = child.GetComponent<MeshRenderer>();
            MeshFilter filter = child.GetComponent<MeshFilter>();
            if (renderer != null && renderer.enabled && filter != null && filter.sharedMesh != null && !child.name.StartsWith(HELPER_PREFIX))
            {
                renderers.Add(renderer);
            }
        }

        return renderers;
    }

    // Mot so vat tach rieng 1 manh nho (bang chu) chi cho 1 muc LOD -> hien cung muc do, neu khong no lo lung mai
    private static List<MeshRenderer> FindExtraParts(Transform parent, List<MeshRenderer> levels)
    {
        List<MeshRenderer> extras = new List<MeshRenderer>();
        Bounds area = levels[0].bounds;
        foreach (MeshRenderer renderer in GetChildRenderers(parent))
        {
            if (!levels.Contains(renderer) && GetNameLevel(renderer) != UNKNOWN_LEVEL && area.Contains(renderer.bounds.center))
            {
                extras.Add(renderer);
            }
        }

        return extras;
    }

    private static LOD[] CreateLods(List<MeshRenderer> levels, List<MeshRenderer> extras)
    {
        LOD[] lods = new LOD[levels.Count];
        for (int i = 0; i < levels.Count; i++)
        {
            List<Renderer> renderers = new List<Renderer> { levels[i] };
            foreach (MeshRenderer extra in extras)
            {
                if (Mathf.Min(GetNameLevel(extra), levels.Count - 1) == i)
                {
                    renderers.Add(extra);
                }
            }

            bool isLast = i == levels.Count - 1;
            lods[i] = new LOD(isLast ? CULL_HEIGHT : SCREEN_HEIGHTS[i], renderers.ToArray());
        }

        return lods;
    }

    // So trong ten khong dang tin (co vat 4 ban deu ten LOD0) -> cung so thi ban nhieu tam giac hon la net hon,
    // van bang nhau thi xem so LOD trong ten vat lieu
    private static int CompareDetail(MeshRenderer a, MeshRenderer b)
    {
        int result = GetNameLevel(a).CompareTo(GetNameLevel(b));
        if (result == 0)
        {
            result = CountIndices(b).CompareTo(CountIndices(a));
        }

        if (result == 0)
        {
            result = GetMaterialLevel(a).CompareTo(GetMaterialLevel(b));
        }

        return result != 0 ? result : a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex());
    }

    private static int GetNameLevel(MeshRenderer renderer)
    {
        Match match = LOD_NUMBER.Match(renderer.name);
        return match.Success ? int.Parse(match.Groups[1].Value) : UNKNOWN_LEVEL;
    }

    private static int GetMaterialLevel(MeshRenderer renderer)
    {
        int total = 0;
        foreach (Material material in renderer.sharedMaterials)
        {
            Match match = material != null ? LOD_NUMBER.Match(material.name) : Match.Empty;
            total += match.Success ? int.Parse(match.Groups[1].Value) : 0;
        }

        return total;
    }

    private static long CountIndices(MeshRenderer renderer)
    {
        Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        long count = 0;
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            count += mesh.GetIndexCount(i);
        }

        return count;
    }

    private static bool IsSameObject(MeshRenderer first, MeshRenderer second)
    {
        Bounds a = first.bounds;
        Bounds b = second.bounds;
        int firstLevel = GetNameLevel(first);
        int secondLevel = GetNameLevel(second);
        bool hasNamedLevels = firstLevel != UNKNOWN_LEVEL && secondLevel != UNKNOWN_LEVEL && firstLevel != secondLevel;
        float sizeTolerance = hasNamedLevels ? MAX_NAMED_SIZE_DIFFERENCE : MAX_SIZE_DIFFERENCE;
        float size = Mathf.Max(a.size.magnitude, b.size.magnitude);
        return (a.center - b.center).magnitude <= size * MAX_CENTER_OFFSET
            && Mathf.Abs(a.size.magnitude - b.size.magnitude) <= size * sizeTolerance;
    }
}
