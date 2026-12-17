using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Model goc co ~130 nhom LOD ma muc sau gan bang muc truoc (vd. CotDienLOD0 va CotDienLOD1 deu 4990 tam giac):
// LOD khong giam gi. Giam luoi muc do bang bo giam luoi cua Unity (MeshLodUtility) ve ~1/2 muc truoc,
// luu mesh moi trong Models/Edited va gan de len MeshFilter (override tren scene, file model khong doi). Chay lai an toan: muc da giam thi bo qua
public static class LodSimplifier
{
    private const string UNDO_NAME = "Simplify LOD Levels";
    private const string MODELS_FOLDER = "Assets/_Denmau/Models";
    private const string EDITED_FOLDER_NAME = "Edited";
    private const string EDITED_FOLDER = MODELS_FOLDER + "/" + EDITED_FOLDER_NAME;
    private const string CONTAINER_SUFFIX = "_SimplifiedLods.asset";
    private const string MESH_SUFFIX = "_Simplified";
    // Muc sau con hon muc nay so voi muc truoc = coi nhu khong giam
    private const float MAX_KEPT_RATIO = 0.75f;
    private const float TARGET_RATIO = 0.5f;
    private const int GENERATED_LEVELS = 4;
    private const int TRIANGLE_CORNERS = 3;

    public static string Build(GameObject root)
    {
        string containerPath = $"{EDITED_FOLDER}/{SanitizeFileName(root.name)}{CONTAINER_SUFFIX}";
        int simplifiedCount = 0;
        int skippedCount = 0;
        long trianglesBefore = 0;
        long trianglesAfter = 0;
        foreach (LODGroup group in root.GetComponentsInChildren<LODGroup>(true))
        {
            LOD[] lods = group.GetLODs();
            for (int level = 1; level < lods.Length; level++)
            {
                MeshFilter previous = GetMainFilter(lods[level - 1]);
                MeshFilter current = GetMainFilter(lods[level]);
                if (previous == null || current == null)
                {
                    continue;
                }

                int previousTriangles = CountTriangles(previous.sharedMesh);
                int currentTriangles = CountTriangles(current.sharedMesh);
                if (currentTriangles <= previousTriangles * MAX_KEPT_RATIO)
                {
                    continue;
                }

                Mesh simplified = Simplify(current.sharedMesh, Mathf.RoundToInt(previousTriangles * TARGET_RATIO));
                if (simplified == null)
                {
                    skippedCount++;
                    continue;
                }

                SaveToContainer(simplified, containerPath);
                Undo.RecordObject(current, UNDO_NAME);
                current.sharedMesh = simplified;
                PrefabUtility.RecordPrefabInstancePropertyModifications(current);
                simplifiedCount++;
                trianglesBefore += currentTriangles;
                trianglesAfter += CountTriangles(simplified);
            }
        }

        AssetDatabase.SaveAssets();
        return $"{simplifiedCount} LOD levels simplified ({trianglesBefore} -> {trianglesAfter} triangles), {skippedCount} could not be reduced";
    }

    private static MeshFilter GetMainFilter(LOD lod)
    {
        // Phan tu dau la ban chinh cua muc; cac manh phu (bang chu...) LodGroupBuilder them sau
        if (lod.renderers == null || lod.renderers.Length == 0 || lod.renderers[0] == null)
        {
            return null;
        }

        MeshFilter filter = lod.renderers[0].GetComponent<MeshFilter>();
        return filter != null && filter.sharedMesh != null ? filter : null;
    }

    private static int CountTriangles(Mesh mesh)
    {
        int count = 0;
        for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
        {
            count += mesh.GetSubMesh(submesh).indexCount / TRIANGLE_CORNERS;
        }

        return count;
    }

    private static Mesh Simplify(Mesh source, int targetTriangles)
    {
        if (!source.isReadable || source.blendShapeCount > 0)
        {
            return null;
        }

        for (int submesh = 0; submesh < source.subMeshCount; submesh++)
        {
            if (source.GetTopology(submesh) != MeshTopology.Triangles)
            {
                return null;
            }
        }

        Mesh work = Object.Instantiate(source);
        try
        {
            MeshLodUtility.GenerateMeshLods(work, GENERATED_LEVELS);
            if (work.lodCount < 2)
            {
                return null;
            }

            int chosen = work.lodCount - 1;
            for (int level = 1; level < work.lodCount; level++)
            {
                if (CountLodTriangles(work, level) <= targetTriangles)
                {
                    chosen = level;
                    break;
                }
            }

            // Vien UV / canh cung bi khoa nen co mesh gan nhu khong giam duoc: giu nguyen con hon tao ban gan giong
            if (CountLodTriangles(work, chosen) > CountTriangles(source) * MAX_KEPT_RATIO)
            {
                return null;
            }

            // Giu du submesh (ke ca rong) de vat lieu tren renderer van khop slot
            return MeshCompactor.Build(work, ReadLodIndices(work, chosen), true, new List<int>(), source.name + MESH_SUFFIX);
        }
        finally
        {
            Object.DestroyImmediate(work);
        }
    }

    private static int CountLodTriangles(Mesh mesh, int level)
    {
        int count = 0;
        for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
        {
            count += (int)mesh.GetLod(submesh, level).indexCount / TRIANGLE_CORNERS;
        }

        return count;
    }

    // Khoang chi so cua 1 muc LOD tinh tu dau submesh
    private static List<int>[] ReadLodIndices(Mesh mesh, int level)
    {
        List<int>[] result = new List<int>[mesh.subMeshCount];
        using (Mesh.MeshDataArray dataArray = Mesh.AcquireReadOnlyMeshData(mesh))
        {
            Mesh.MeshData data = dataArray[0];
            bool isUInt32 = data.indexFormat == IndexFormat.UInt32;
            NativeArray<int> indices32 = isUInt32 ? data.GetIndexData<int>() : default;
            NativeArray<ushort> indices16 = isUInt32 ? default : data.GetIndexData<ushort>();
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                SubMeshDescriptor descriptor = mesh.GetSubMesh(submesh);
                MeshLodRange range = mesh.GetLod(submesh, level);
                int start = descriptor.indexStart + (int)range.indexStart;
                int count = (int)range.indexCount;
                List<int> list = new List<int>(count);
                for (int i = 0; i < count; i++)
                {
                    int index = isUInt32 ? indices32[start + i] : indices16[start + i];
                    list.Add(index + descriptor.baseVertex);
                }

                result[submesh] = list;
            }
        }

        return result;
    }

    // Gom het mesh cua 1 model vao 1 file thay vi hang tram file le
    private static void SaveToContainer(Mesh mesh, string containerPath)
    {
        if (!AssetDatabase.IsValidFolder(EDITED_FOLDER))
        {
            AssetDatabase.CreateFolder(MODELS_FOLDER, EDITED_FOLDER_NAME);
        }

        if (AssetDatabase.LoadMainAssetAtPath(containerPath) == null)
        {
            AssetDatabase.CreateAsset(mesh, containerPath);
            return;
        }

        AssetDatabase.AddObjectToAsset(mesh, containerPath);
    }

    private static string SanitizeFileName(string fileName)
    {
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            fileName = fileName.Replace(invalid, '_');
        }

        return fileName;
    }
}
