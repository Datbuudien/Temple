using UnityEditor;
using UnityEngine;

// Truoc day giam luoi cac muc LOD bang MeshLodUtility (luu o Models/Edited/*_SimplifiedLods.asset). Nguoi dung che xau (17/12/2026):
// bo giam luoi tu dong nuot chi tiet mong (khung cua, cua so) -> nha o xa chi con 1 khoi. Ca khuon vien o LOD0 moi ~660k tam giac,
// Quest 3 chiu duoc, nen tra lai luoi goc cua model thay vi giam. Dung tao lai bo giam luoi kieu nay.
public static class LodSimplifier
{
    private const string UNDO_NAME = "Restore Original LOD Meshes";
    private const string MESH_PROPERTY = "m_Mesh";
    private const string CONTAINER_FOLDER = "Assets/_Denmau/Models/Edited/";
    private const string CONTAINER_SUFFIX = "_SimplifiedLods.asset";

    // Tra MeshFilter ve mesh goc trong model; MeshCollider dang dung mesh da giam (dung tren muc LOD tho nhat) cung doi theo.
    // Khong xoa file mesh da giam: scene chua luu van tro toi no, xoa ngay se thanh Missing
    public static string Revert(params GameObject[] roots)
    {
        int revertedCount = 0;
        int colliderCount = 0;
        int failedCount = 0;
        foreach (GameObject root in roots)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh simplified = filter.sharedMesh;
                string containerPath = GetContainerPath(simplified);
                if (containerPath == null)
                {
                    continue;
                }

                if (!RestoreFilter(filter))
                {
                    failedCount++;
                    continue;
                }

                revertedCount++;
                colliderCount += ReplaceColliderMesh(filter.gameObject, simplified, filter.sharedMesh);
            }
        }

        return $"{revertedCount} LOD meshes back to the model's own ({colliderCount} colliders too), {failedCount} could not be restored";
    }

    private static string GetContainerPath(Mesh mesh)
    {
        if (mesh == null)
        {
            return null;
        }

        string path = AssetDatabase.GetAssetPath(mesh);
        return path.StartsWith(CONTAINER_FOLDER) && path.EndsWith(CONTAINER_SUFFIX) ? path : null;
    }

    private static bool RestoreFilter(MeshFilter filter)
    {
        MeshFilter source = PrefabUtility.GetCorrespondingObjectFromSource(filter);
        if (source == null || source.sharedMesh == null || !PrefabUtility.IsPartOfPrefabInstance(filter))
        {
            return false;
        }

        SerializedObject serialized = new SerializedObject(filter);
        PrefabUtility.RevertPropertyOverride(serialized.FindProperty(MESH_PROPERTY), InteractionMode.UserAction);
        return filter.sharedMesh == source.sharedMesh;
    }

    private static int ReplaceColliderMesh(GameObject target, Mesh simplified, Mesh original)
    {
        int count = 0;
        foreach (MeshCollider collider in target.GetComponents<MeshCollider>())
        {
            if (collider.sharedMesh != simplified)
            {
                continue;
            }

            Undo.RecordObject(collider, UNDO_NAME);
            collider.sharedMesh = original;
            PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            count++;
        }

        return count;
    }
}
