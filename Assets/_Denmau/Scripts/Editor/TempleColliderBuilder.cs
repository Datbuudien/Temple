using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Model .glb khong co collider -> gan MeshCollider cho san, tuong, do vat lon de tia teleport bi tuong chan va tim duoc cho dung.
// Chi dung 1 muc LOD cho moi vat, bo qua tan la va do cung nho.
// Tuong / nha trong model gop chung mesh voi kinh, hoa van trong suot -> xet theo ti le dien tich, khong loai ca vat chi vi co 1 mieng kinh
// Object ten "Collider*" la khoi va cham tac gia model dung san cho than cay: dung lam collider va tat hinh (khoi trang lo ra quanh goc cay)
public static class TempleColliderBuilder
{
    private const string UNDO_NAME = "Build Temple Colliders";
    private const string HELPER_PREFIX = "Collider";
    private const float MIN_OBJECT_SIZE = 0.4f;
    // Do tren 2 model: tuong, ban tho, bon cay <= 0.82; tan cay lon >= 0.88
    private const float MAX_SEE_THROUGH_SHARE = 0.85f;
    private const int NO_LOD = -1;
    private static readonly Regex LOD_NAME = new Regex(@"^LOD(\d+)", RegexOptions.IgnoreCase);

    public static string Build(GameObject root)
    {
        int added = 0;
        int hiddenHelpers = 0;
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            bool isHelper = IsHelper(renderer.transform);
            if (isHelper && renderer.enabled)
            {
                Undo.RecordObject(renderer, UNDO_NAME);
                renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                hiddenHelpers++;
            }

            if (!isHelper && !ShouldCollide(renderer))
            {
                continue;
            }

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || renderer.GetComponent<Collider>() != null)
            {
                continue;
            }

            MeshCollider collider = Undo.AddComponent<MeshCollider>(renderer.gameObject);
            collider.sharedMesh = filter.sharedMesh;
            added++;
        }

        return $"{added} colliders added, {hiddenHelpers} helper shapes hidden";
    }

    private static bool ShouldCollide(MeshRenderer renderer)
    {
        Transform transform = renderer.transform;
        Vector3 size = renderer.bounds.size;
        if (Mathf.Max(size.x, size.y, size.z) < MIN_OBJECT_SIZE || HasHelperSibling(transform)
            || !IsMostDetailedLod(transform))
        {
            return false;
        }

        return GetSeeThroughShare(renderer) <= MAX_SEE_THROUGH_SHARE;
    }

    private static bool IsHelper(Transform transform)
    {
        return transform.name.StartsWith(HELPER_PREFIX);
    }

    // Cay da co khoi va cham rieng -> khong lay them luoi than + la
    private static bool HasHelperSibling(Transform transform)
    {
        if (transform.parent == null)
        {
            return false;
        }

        foreach (Transform sibling in transform.parent)
        {
            if (IsHelper(sibling))
            {
                return true;
            }
        }

        return false;
    }

    private static float GetSeeThroughShare(Renderer renderer)
    {
        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
        {
            return 0f;
        }

        Mesh mesh = filter.sharedMesh;
        Material[] materials = renderer.sharedMaterials;
        Vector3[] vertices = mesh.vertices;
        float total = 0f;
        float seeThrough = 0f;
        for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
        {
            float area = GetArea(vertices, mesh.GetTriangles(i));
            total += area;
            if (materials[i] != null && materials[i].renderQueue >= (int)RenderQueue.AlphaTest)
            {
                seeThrough += area;
            }
        }

        return total > 0f ? seeThrough / total : 0f;
    }

    private static float GetArea(Vector3[] vertices, int[] triangles)
    {
        float area = 0f;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 corner = vertices[triangles[i]];
            area += Vector3.Cross(vertices[triangles[i + 1]] - corner, vertices[triangles[i + 2]] - corner).magnitude * 0.5f;
        }

        return area;
    }

    private static bool IsMostDetailedLod(Transform transform)
    {
        int level = GetLodLevel(transform.name);
        if (level == NO_LOD || transform.parent == null)
        {
            return true;
        }

        foreach (Transform sibling in transform.parent)
        {
            int siblingLevel = GetLodLevel(sibling.name);
            if (siblingLevel != NO_LOD && siblingLevel < level)
            {
                return false;
            }
        }

        return true;
    }

    private static int GetLodLevel(string objectName)
    {
        Match match = LOD_NAME.Match(objectName);
        return match.Success ? int.Parse(match.Groups[1].Value) : NO_LOD;
    }
}
