using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Cung cach lam voi Teleport Anchor Generator cua Test_3D: quet collider cua map theo luoi luc giac, khoang cach luoi tinh tu tam teleport
// -> pad ke nhau luon teleport toi duoc. Bo diem: doc qua, sat mep, bi tuong / do vat chan than nguoi, tren cao, khong toi duoc tu diem xuat phat.
// Khac Test_3D: xet moi tang be mat tren 1 cot thang dung (khong chi mat tren cung) nen dat duoc pad duoi mai den,
// va khong dat pad rieng tren mat box (o day box la ban tho)
public static class TeleportAnchorGenerator
{
    private const string ROOT_NAME = "TeleportPoints";
    private const string ANCHOR_NAME_FORMAT = "TP_{0:000}";
    private const string UNDO_GENERATE = "Generate Teleport Anchors";

    // Luoi cach = 75% tam teleport: hut 1 diem (bi loai) van con diem khac trong tam
    private const float SPACING_RATIO = 0.75f;
    // sqrt(3)/2: khoang cach hang cua luoi luc giac deu
    private const float HEX_ROW_RATIO = 0.8660254f;
    // Diem luoi roi vao tuong / mep thi thu lech quanh do mot chut truoc khi bo
    private const float SEARCH_RADIUS_RATIO = 0.3f;
    private const int SEARCH_DIRECTIONS = 6;
    private const float RAY_START_ABOVE = 1f;
    private const float RAY_EXTRA_LENGTH = 2f;
    private const float EDGE_PROBE_HEIGHT = 0.5f;
    private const float EDGE_HEIGHT_TOLERANCE = 0.15f;
    // Capsule than nguoi nhac len khoi san de doc nhe khong bi tinh la chan
    private const float CLEARANCE_LIFT = 0.2f;
    // Tam nhin tu mat nguoi dung o diem A toi chan diem B: bi chan = khong teleport duoc
    private const float EYE_HEIGHT = 1.5f;
    private const float TARGET_LIFT = 0.3f;
    private const float ROOF_CHECK_HEIGHT = 20f;
    // Nang pad khoi mat san de khong nhap nhay
    private const float SURFACE_OFFSET = 0.01f;

    private static readonly Vector3[] EDGE_DIRECTIONS = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };

    public static float GetSpacing(TeleportAnchorSettings settings)
    {
        return settings.maxTeleportDistance * SPACING_RATIO;
    }

    public static int Generate(TeleportAnchorSettings settings, GameObject anchorPrefab)
    {
        // Edit mode khong tu dong bo transform sang physics -> raycast co the trung vi tri cu
        Physics.SyncTransforms();
        HashSet<Collider> colliders = new HashSet<Collider>();
        Bounds bounds = new Bounds();
        foreach (Collider collider in settings.mapRoot.GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled || collider.isTrigger)
            {
                continue;
            }

            if (colliders.Count == 0)
            {
                bounds = collider.bounds;
            }
            else
            {
                bounds.Encapsulate(collider.bounds);
            }

            colliders.Add(collider);
        }

        if (colliders.Count == 0)
        {
            return 0;
        }

        List<Vector3> points = KeepReachable(SampleGrid(settings, colliders, bounds), settings, colliders);
        Undo.SetCurrentGroupName(UNDO_GENERATE);
        int undoGroup = Undo.GetCurrentGroup();
        Transform group = RecreateGroup(settings.mapRoot.scene, settings.groupName);
        for (int i = 0; i < points.Count; i++)
        {
            CreateAnchor(anchorPrefab, group, points[i], i);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(settings.mapRoot.scene);
        return points.Count;
    }

    public static Transform FindGroup(Scene scene, string groupName)
    {
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            if (sceneRoot.name == ROOT_NAME)
            {
                return sceneRoot.transform.Find(groupName);
            }
        }

        return null;
    }

    private static List<Vector3> SampleGrid(TeleportAnchorSettings settings, HashSet<Collider> colliders, Bounds bounds)
    {
        List<Vector3> result = new List<Vector3>();
        float spacing = GetSpacing(settings);
        float rowStep = spacing * HEX_ROW_RATIO;
        float half = spacing * 0.5f;
        int row = 0;
        for (float z = bounds.min.z + half * 0.5f; z <= bounds.max.z; z += rowStep)
        {
            float offset = row % 2 == 0 ? 0f : half;
            for (float x = bounds.min.x + half * 0.5f + offset; x <= bounds.max.x; x += spacing)
            {
                if (TryFindStandPointNear(x, z, settings, colliders, bounds, out Vector3 point))
                {
                    result.Add(point);
                }
            }

            row++;
        }

        return result;
    }

    private static bool TryFindStandPointNear(float x, float z, TeleportAnchorSettings settings, HashSet<Collider> colliders, Bounds bounds, out Vector3 point)
    {
        if (TryGetStandPoint(x, z, settings, colliders, bounds, out point))
        {
            return true;
        }

        float searchRadius = GetSpacing(settings) * SEARCH_RADIUS_RATIO;
        for (int i = 0; i < SEARCH_DIRECTIONS; i++)
        {
            float angle = i * Mathf.PI * 2f / SEARCH_DIRECTIONS;
            float sampleX = x + Mathf.Cos(angle) * searchRadius;
            float sampleZ = z + Mathf.Sin(angle) * searchRadius;
            if (TryGetStandPoint(sampleX, sampleZ, settings, colliders, bounds, out point))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetStandPoint(float x, float z, TeleportAnchorSettings settings, HashSet<Collider> colliders, Bounds bounds, out Vector3 point)
    {
        point = Vector3.zero;
        float minNormalY = Mathf.Cos(settings.maxSlopeAngle * Mathf.Deg2Rad);
        Vector3 origin = new Vector3(x, bounds.max.y + RAY_START_ABOVE, z);
        foreach (RaycastHit hit in RaycastMap(origin, Vector3.down, bounds.size.y + RAY_START_ABOVE + RAY_EXTRA_LENGTH, colliders))
        {
            // Mai nha, xa ngang, mat ban: bo qua, xet tiep be mat ben duoi
            if (Mathf.Abs(hit.point.y - settings.startPoint.y) > settings.maxStandHeight || hit.normal.y < minNormalY)
            {
                continue;
            }

            // Be mat dung duoc dau tien la san; ben duoi nua chi con nen mong -> khong xet tiep
            if (!IsFlatAround(hit.point, settings, colliders) || !HasClearance(hit.point, settings, colliders)
                || IsNearAny(hit.point, settings.keepClear, settings.keepClearRadius)
                || (settings.requireRoof && !HasRoof(hit.point, colliders)))
            {
                return false;
            }

            point = hit.point;
            return true;
        }

        return false;
    }

    private static bool HasRoof(Vector3 feet, HashSet<Collider> colliders)
    {
        return RaycastMap(feet + Vector3.up * EYE_HEIGHT, Vector3.up, ROOF_CHECK_HEIGHT, colliders).Count > 0;
    }

    // Du rong cho 1 nguoi: 4 diem quanh ban kinh than deu co san cung do cao (khong sat mep bac thang)
    private static bool IsFlatAround(Vector3 center, TeleportAnchorSettings settings, HashSet<Collider> colliders)
    {
        float length = EDGE_PROBE_HEIGHT + EDGE_HEIGHT_TOLERANCE * 2f;
        foreach (Vector3 direction in EDGE_DIRECTIONS)
        {
            Vector3 origin = center + direction * settings.playerRadius + Vector3.up * EDGE_PROBE_HEIGHT;
            List<RaycastHit> hits = RaycastMap(origin, Vector3.down, length, colliders);
            if (hits.Count == 0 || Mathf.Abs(hits[0].point.y - center.y) > EDGE_HEIGHT_TOLERANCE)
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasClearance(Vector3 feet, TeleportAnchorSettings settings, HashSet<Collider> colliders)
    {
        Vector3 bottom = feet + Vector3.up * (settings.playerRadius + CLEARANCE_LIFT);
        Vector3 top = feet + Vector3.up * Mathf.Max(settings.playerHeight - settings.playerRadius, settings.playerRadius + CLEARANCE_LIFT);
        foreach (Collider overlap in Physics.OverlapCapsule(bottom, top, settings.playerRadius, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            if (colliders.Contains(overlap))
            {
                return false;
            }
        }

        return true;
    }

    // Chi tinh collider cua map: bo qua nguoi choi, pad cu
    private static List<RaycastHit> RaycastMap(Vector3 origin, Vector3 direction, float length, HashSet<Collider> colliders)
    {
        List<RaycastHit> hits = new List<RaycastHit>();
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, length, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            if (colliders.Contains(hit.collider))
            {
                hits.Add(hit);
            }
        }

        hits.Sort(CompareByDistance);
        return hits;
    }

    private static int CompareByDistance(RaycastHit a, RaycastHit b)
    {
        return a.distance.CompareTo(b.distance);
    }

    // Loang tu diem xuat phat: A -> B duoc neu trong tam teleport va mat nguoi o A nhin thay chan B
    private static List<Vector3> KeepReachable(List<Vector3> points, TeleportAnchorSettings settings, HashSet<Collider> colliders)
    {
        List<Vector3> reachable = new List<Vector3>();
        List<Vector3> remaining = new List<Vector3>(points);
        Queue<Vector3> queue = new Queue<Vector3>();
        queue.Enqueue(settings.startPoint);
        while (queue.Count > 0)
        {
            Vector3 from = queue.Dequeue();
            for (int i = remaining.Count - 1; i >= 0; i--)
            {
                if (!CanTeleport(from, remaining[i], settings, colliders))
                {
                    continue;
                }

                reachable.Add(remaining[i]);
                queue.Enqueue(remaining[i]);
                remaining.RemoveAt(i);
            }
        }

        return reachable;
    }

    private static bool CanTeleport(Vector3 from, Vector3 to, TeleportAnchorSettings settings, HashSet<Collider> colliders)
    {
        Vector2 horizontal = new Vector2(to.x - from.x, to.z - from.z);
        if (horizontal.sqrMagnitude > settings.maxTeleportDistance * settings.maxTeleportDistance)
        {
            return false;
        }

        Vector3 eye = from + Vector3.up * EYE_HEIGHT;
        Vector3 delta = to + Vector3.up * TARGET_LIFT - eye;
        return RaycastMap(eye, delta.normalized, delta.magnitude, colliders).Count == 0;
    }

    private static bool IsNearAny(Vector3 point, List<Vector3> targets, float distance)
    {
        foreach (Vector3 target in targets)
        {
            if ((point - target).sqrMagnitude < distance * distance)
            {
                return true;
            }
        }

        return false;
    }

    private static Transform RecreateGroup(Scene scene, string groupName)
    {
        Transform root = null;
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            if (sceneRoot.name == ROOT_NAME)
            {
                root = sceneRoot.transform;
                break;
            }
        }

        if (root == null)
        {
            GameObject rootObject = new GameObject(ROOT_NAME);
            SceneManager.MoveGameObjectToScene(rootObject, scene);
            Undo.RegisterCreatedObjectUndo(rootObject, UNDO_GENERATE);
            root = rootObject.transform;
        }

        Transform oldGroup = root.Find(groupName);
        if (oldGroup != null)
        {
            Undo.DestroyObjectImmediate(oldGroup.gameObject);
        }

        GameObject group = new GameObject(groupName);
        group.transform.SetParent(root, false);
        Undo.RegisterCreatedObjectUndo(group, UNDO_GENERATE);
        return group.transform;
    }

    private static void CreateAnchor(GameObject anchorPrefab, Transform group, Vector3 point, int index)
    {
        CreateAnchor(anchorPrefab, group, point, string.Format(ANCHOR_NAME_FORMAT, index));
    }

    // point = mat dat noi dat be. TempleTourSetupMenu dung de dat be thuong o cho cong cu
    public static GameObject CreateAnchor(GameObject anchorPrefab, Transform group, Vector3 point, string anchorName)
    {
        GameObject anchor = (GameObject)PrefabUtility.InstantiatePrefab(anchorPrefab, group);
        anchor.name = anchorName;
        anchor.transform.SetPositionAndRotation(point + Vector3.up * SURFACE_OFFSET, Quaternion.identity);

        // Giu huong nhin khi toi pad, can phai xoay mui ten huong teleport (giong Test_3D)
        foreach (TeleportationAnchor teleportAnchor in anchor.GetComponentsInChildren<TeleportationAnchor>(true))
        {
            teleportAnchor.matchOrientation = MatchOrientation.WorldSpaceUp;
            teleportAnchor.matchDirectionalInput = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(teleportAnchor);
        }

        Undo.RegisterCreatedObjectUndo(anchor, UNDO_GENERATE);
        return anchor;
    }
}
