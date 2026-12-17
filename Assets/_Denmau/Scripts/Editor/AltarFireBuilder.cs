using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Lua nen va dau nhang chay do tren cac ban tho cua noi that den chinh, chi luc toi.
// Moi object nen* trong model la 1 cap chan nen -> 2 ngon lua o dinh 2 cay + 1 den point do vang giua cap.
// Moi bat huong nhang* co chan nhang -> 1 dom do o dau nhang. Tat ca nam duoi AltarFires, dieu khien boi AltarFireController.
// Chay lai = dung lai tu dau
public static class AltarFireBuilder
{
    private const string ROOT_NAME = "AltarFires";
    private const string CANDLE_PREFIX = "Candle_";
    private const string INCENSE_PREFIX = "Incense_";
    private const string LIGHT_PREFIX = "FireLight_";
    // Ten object trong model den chinh: nen = cap chan nen, nhang = bat huong (lu dong cung ten nhung khong cam nhang)
    private static readonly Regex CANDLE_NAME = new Regex(@"^nen(\.\d+)?$");
    private static readonly Regex INCENSE_NAME = new Regex(@"^nhang(\.\d+)?$");
    // Bat huong co cam nhang = luoi nhieu phan (bat, tro, chan nhang...); lu dong chi co 2
    private const int INCENSE_MIN_SUBMESHES = 5;

    private const string SHADER_NAME = "DenMau/Environment/Altar Flame";
    private const string MESH_FOLDER = "Assets/_Denmau/Models/AltarFire";
    private const string MATERIAL_FOLDER = "Assets/_Denmau/Materials/AltarFire";
    private const string QUAD_MESH_PATH = MESH_FOLDER + "/AltarFire_Quad.asset";
    private const string FLAME_MATERIAL_PATH = MATERIAL_FOLDER + "/M_CandleFlame.mat";
    private const string EMBER_MATERIAL_PATH = MATERIAL_FOLDER + "/M_IncenseEmber.mat";
    private const string CORE_COLOR_PROPERTY = "_CoreColor";
    private const string EDGE_COLOR_PROPERTY = "_EdgeColor";
    private const string HALO_COLOR_PROPERTY = "_HaloColor";
    private const string FLAME_WIDTH_PROPERTY = "_FlameWidth";
    private const string FLAME_HEIGHT_PROPERTY = "_FlameHeight";
    private const string HALO_RADIUS_PROPERTY = "_HaloRadius";
    private const string HALO_STRENGTH_PROPERTY = "_HaloStrength";
    private const string INTENSITY_PROPERTY = "_Intensity";
    private const string FLICKER_SPEED_PROPERTY = "_FlickerSpeed";
    private const string FLICKER_PROPERTY = "_Flicker";
    // Shader dung quad tu uv, luoi chi can bounds du lon cho quang sang lon nhat
    private const float QUAD_BOUNDS_SIZE = 0.4f;

    // 2 cay nen cua 1 cap cach nhau xa hon khoang nay theo truc dai cua cap
    private const float CANDLE_GAP = 0.03f;
    // Dinh nen = cac dinh cao nhat trong khoang nay
    private const float TIP_BAND = 0.02f;
    // Que nhang trong model = cac mat phang cheo (4-12 dinh) ve chan nhang + tro cong; cot treo vong nhang la mat phang thang truc (1 chieu ~0)
    private const int STICK_MAX_VERTICES = 12;
    private const float STICK_MIN_SPREAD = 0.03f;
    // Tro cong (cho dau nhang con chay) nam o khoang 3/4 chieu cao bo nhang
    private const float EMBER_HEIGHT_RATIO = 0.78f;
    // 3 dom lech nhau trong bo nhang, moi dom chap chon rieng (pha theo vi tri)
    private static readonly Vector3[] EMBER_OFFSETS =
    {
        new Vector3(-0.022f, 0f, 0.004f),
        new Vector3(0.018f, 0.014f, 0.012f),
        new Vector3(0.004f, -0.012f, -0.018f),
    };

    // Den that dat truoc mat ban tho (phia thoang) va cao hon dinh nen: dat giua cap nen se nam lot trong lu dong / bo nhang va lam chay sang chung
    private const float LIGHT_FORWARD = 0.7f;
    private const float LIGHT_LIFT = 0.45f;
    // Do phia thoang bang tia ngang tren mat do cung
    private const float FRONT_PROBE_LIFT = 0.3f;
    private const float FRONT_PROBE_DISTANCE = 3f;

    private const float LIGHT_INTENSITY = 1f;
    private const float LIGHT_RANGE = 3.5f;
    private static readonly Color LIGHT_COLOR = new Color(1f, 0.45f, 0.15f);

    // Ngon lua nen tho: thon, vang trang o loi, cam do o vien
    private const float FLAME_HALF_WIDTH = 0.014f;
    private const float FLAME_HEIGHT = 0.07f;
    private const float FLAME_HALO_RADIUS = 0.14f;
    private const float FLAME_HALO_STRENGTH = 0.5f;
    private const float FLAME_INTENSITY = 1.4f;
    private const float FLAME_FLICKER_SPEED = 9f;
    private const float FLAME_FLICKER = 0.35f;
    private static readonly Color FLAME_CORE = new Color(1f, 0.93f, 0.7f);
    private static readonly Color FLAME_EDGE = new Color(1f, 0.38f, 0.06f);
    private static readonly Color FLAME_HALO = new Color(1f, 0.42f, 0.1f);

    // Dau nhang: dom tron nho do, tho cham
    private const float EMBER_HALF_WIDTH = 0.004f;
    private const float EMBER_HEIGHT = 0.008f;
    private const float EMBER_HALO_RADIUS = 0.03f;
    private const float EMBER_HALO_STRENGTH = 0.8f;
    private const float EMBER_INTENSITY = 1.2f;
    private const float EMBER_FLICKER_SPEED = 1.5f;
    private const float EMBER_FLICKER = 0.3f;
    private static readonly Color EMBER_CORE = new Color(1f, 0.6f, 0.3f);
    private static readonly Color EMBER_EDGE = new Color(1f, 0.15f, 0.04f);
    private static readonly Color EMBER_HALO = new Color(1f, 0.12f, 0.02f);

    public static string Build(Scene scene, GameObject temple, TimeOfDayController timeOfDay, Transform player)
    {
        Shader shader = Shader.Find(SHADER_NAME);
        if (temple == null || timeOfDay == null || player == null || shader == null)
        {
            return $"skipped, the main temple, Time Of Day, player or shader '{SHADER_NAME}' not found.";
        }

        Mesh quad = LoadOrCreateQuad();
        Material flameMaterial = LoadOrCreateMaterial(shader, FLAME_MATERIAL_PATH);
        SetLook(flameMaterial, FLAME_CORE, FLAME_EDGE, FLAME_HALO, FLAME_HALF_WIDTH, FLAME_HEIGHT, FLAME_HALO_RADIUS, FLAME_HALO_STRENGTH, FLAME_INTENSITY, FLAME_FLICKER_SPEED, FLAME_FLICKER);
        Material emberMaterial = LoadOrCreateMaterial(shader, EMBER_MATERIAL_PATH);
        SetLook(emberMaterial, EMBER_CORE, EMBER_EDGE, EMBER_HALO, EMBER_HALF_WIDTH, EMBER_HEIGHT, EMBER_HALO_RADIUS, EMBER_HALO_STRENGTH, EMBER_INTENSITY, EMBER_FLICKER_SPEED, EMBER_FLICKER);
        AssetDatabase.SaveAssets();

        Transform root = AmbienceSetupMenu.RecreateRoot(scene, ROOT_NAME);
        Physics.SyncTransforms();
        List<Renderer> fireRenderers = new List<Renderer>();
        List<Light> fireLights = new List<Light>();
        List<Transform> lightCandles = new List<Transform>();
        int incenseCount = 0;
        foreach (Transform child in temple.transform)
        {
            if (!child.gameObject.activeInHierarchy)
            {
                continue;
            }

            MeshFilter shape = FindMostDetailedMesh(child);
            if (shape == null)
            {
                continue;
            }

            if (CANDLE_NAME.IsMatch(child.name))
            {
                List<Vector3> tips = FindCandleTips(shape);
                Vector3 middle = Vector3.zero;
                for (int i = 0; i < tips.Count; i++)
                {
                    fireRenderers.Add(CreateFire(root, $"{CANDLE_PREFIX}{child.name}_{i + 1}", tips[i], quad, flameMaterial));
                    middle += tips[i];
                }

                middle /= tips.Count;
                Vector3 front = FindFront(middle, tips[tips.Count - 1] - tips[0]);
                fireLights.Add(CreateLight(root, LIGHT_PREFIX + child.name, middle + front * LIGHT_FORWARD + Vector3.up * LIGHT_LIFT));
                lightCandles.Add(fireRenderers[fireRenderers.Count - tips.Count].transform);
                continue;
            }

            if (INCENSE_NAME.IsMatch(child.name) && shape.sharedMesh.subMeshCount >= INCENSE_MIN_SUBMESHES
                && TryFindIncenseSticks(shape, out Bounds sticks))
            {
                Vector3 embers = new Vector3(sticks.center.x, sticks.min.y + sticks.size.y * EMBER_HEIGHT_RATIO, sticks.center.z);
                for (int i = 0; i < EMBER_OFFSETS.Length; i++)
                {
                    fireRenderers.Add(CreateFire(root, $"{INCENSE_PREFIX}{child.name}_{i + 1}", embers + EMBER_OFFSETS[i], quad, emberMaterial));
                }

                incenseCount++;
            }
        }

        if (fireLights.Count == 0)
        {
            Undo.DestroyObjectImmediate(root.gameObject);
            return "skipped, no candle holders ('nen*') found in the main temple.";
        }

        SerializedObject controller = new SerializedObject(root.gameObject.AddComponent<AltarFireController>());
        controller.FindProperty("timeOfDay").objectReferenceValue = timeOfDay;
        controller.FindProperty("player").objectReferenceValue = player;
        AmbienceSetupMenu.AssignArray(controller, "fireRenderers", fireRenderers);
        AmbienceSetupMenu.AssignArray(controller, "fireLights", fireLights);
        AmbienceSetupMenu.AssignArray(controller, "lightCandles", lightCandles);
        controller.ApplyModifiedPropertiesWithoutUndo();
        int candleCount = fireRenderers.Count - incenseCount * EMBER_OFFSETS.Length;
        return $"{candleCount} candle flames on {fireLights.Count} altars, {incenseCount} incense pots, {fireLights.Count} warm point lights (the nearest ones turn on).";
    }

    // Moi muc LOD la 1 object con; muc nhieu dinh nhat (LOD0) do vi tri chuan nhat
    private static MeshFilter FindMostDetailedMesh(Transform holder)
    {
        MeshFilter best = null;
        foreach (MeshFilter filter in holder.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh != null && (best == null || filter.sharedMesh.vertexCount > best.sharedMesh.vertexCount))
            {
                best = filter;
            }
        }

        return best;
    }

    private static List<Vector3> GetWorldVertices(MeshFilter filter)
    {
        List<Vector3> points = new List<Vector3>();
        foreach (Vector3 vertex in filter.sharedMesh.vertices)
        {
            points.Add(filter.transform.TransformPoint(vertex));
        }

        return points;
    }

    // Vung que nhang = gop cac mat phang cheo nho; khong co (bat chi co tro) thi bo qua
    private static bool TryFindIncenseSticks(MeshFilter filter, out Bounds sticks)
    {
        Mesh mesh = filter.sharedMesh;
        Vector3[] vertices = mesh.vertices;
        sticks = default;
        bool found = false;
        for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
        {
            HashSet<int> indices = new HashSet<int>(mesh.GetTriangles(subMesh));
            if (indices.Count == 0 || indices.Count > STICK_MAX_VERTICES)
            {
                continue;
            }

            List<Vector3> points = new List<Vector3>();
            foreach (int index in indices)
            {
                points.Add(filter.transform.TransformPoint(vertices[index]));
            }

            Bounds part = GetBounds(points);
            if (Mathf.Min(part.size.x, part.size.z) < STICK_MIN_SPREAD)
            {
                continue;
            }

            if (!found)
            {
                sticks = part;
                found = true;
                continue;
            }

            sticks.Encapsulate(part);
        }

        return found;
    }

    // Phia truoc ban tho = phia vuong goc voi cap nen ma tia ngang di xa hon (sau lung la tuong / khung tho)
    private static Vector3 FindFront(Vector3 middle, Vector3 pairAxis)
    {
        Vector3 side = new Vector3(-pairAxis.z, 0f, pairAxis.x);
        side = side.sqrMagnitude > 0f ? side.normalized : Vector3.forward;
        Vector3 origin = middle + Vector3.up * FRONT_PROBE_LIFT;
        return GetFreeDistance(origin, side) >= GetFreeDistance(origin, -side) ? side : -side;
    }

    private static float GetFreeDistance(Vector3 origin, Vector3 direction)
    {
        return Physics.Raycast(origin, direction, out RaycastHit hit, FRONT_PROBE_DISTANCE, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.distance
            : FRONT_PROBE_DISTANCE;
    }

    private static Bounds GetBounds(List<Vector3> points)
    {
        Bounds bounds = new Bounds(points[0], Vector3.zero);
        foreach (Vector3 point in points)
        {
            bounds.Encapsulate(point);
        }

        return bounds;
    }

    // Cat cap chan nen theo truc dai: khe trong giua 2 cay chia luoi thanh tung cay
    private static List<Vector3> FindCandleTips(MeshFilter filter)
    {
        List<Vector3> points = GetWorldVertices(filter);
        Bounds bounds = GetBounds(points);
        bool alongX = bounds.size.x >= bounds.size.z;
        points.Sort((a, b) => alongX ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));
        List<Vector3> tips = new List<Vector3>();
        List<Vector3> current = new List<Vector3>();
        for (int i = 0; i < points.Count; i++)
        {
            float step = i == 0 ? 0f : (alongX ? points[i].x - points[i - 1].x : points[i].z - points[i - 1].z);
            if (step > CANDLE_GAP)
            {
                tips.Add(FindTop(current, TIP_BAND));
                current.Clear();
            }

            current.Add(points[i]);
        }

        tips.Add(FindTop(current, TIP_BAND));
        return tips;
    }

    // Tam cua cac dinh cao nhat, giu do cao dinh
    private static Vector3 FindTop(List<Vector3> points, float band)
    {
        float top = float.MinValue;
        foreach (Vector3 point in points)
        {
            top = Mathf.Max(top, point.y);
        }

        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (Vector3 point in points)
        {
            if (point.y >= top - band)
            {
                sum += point;
                count++;
            }
        }

        Vector3 center = sum / count;
        return new Vector3(center.x, top, center.z);
    }

    private static MeshRenderer CreateFire(Transform root, string objectName, Vector3 position, Mesh quad, Material material)
    {
        GameObject fire = new GameObject(objectName);
        fire.transform.SetParent(root, false);
        fire.transform.position = position;
        fire.AddComponent<MeshFilter>().sharedMesh = quad;
        MeshRenderer renderer = fire.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        // AltarFireController bat khi troi toi
        renderer.enabled = false;
        return renderer;
    }

    private static Light CreateLight(Transform root, string objectName, Vector3 position)
    {
        GameObject lightObject = new GameObject(objectName);
        lightObject.transform.SetParent(root, false);
        lightObject.transform.position = position;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = LIGHT_COLOR;
        light.intensity = LIGHT_INTENSITY;
        light.range = LIGHT_RANGE;
        // Den point do bong = 6 lan ve bong, qua nang cho Quest
        light.shadows = LightShadows.None;
        light.lightmapBakeType = LightmapBakeType.Realtime;
        // AltarFireController bat khi troi toi
        light.enabled = false;
        return light;
    }

    private static Mesh LoadOrCreateQuad()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(QUAD_MESH_PATH);
        if (mesh != null)
        {
            return mesh;
        }

        EnsureFolder(MESH_FOLDER);
        mesh = new Mesh { name = Path.GetFileNameWithoutExtension(QUAD_MESH_PATH) };
        mesh.vertices = new Vector3[4];
        mesh.uv = new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        // Dinh deu o goc, shader moi dung quad -> bounds tu tinh se bang 0 va bi cull sai
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * QUAD_BOUNDS_SIZE);
        AssetDatabase.CreateAsset(mesh, QUAD_MESH_PATH);
        return mesh;
    }

    private static Material LoadOrCreateMaterial(Shader shader, string path)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            EnsureFolder(MATERIAL_FOLDER);
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = shader;
        return material;
    }

    private static void SetLook(Material material, Color core, Color edge, Color halo, float halfWidth, float height,
        float haloRadius, float haloStrength, float intensity, float flickerSpeed, float flicker)
    {
        material.SetColor(CORE_COLOR_PROPERTY, core);
        material.SetColor(EDGE_COLOR_PROPERTY, edge);
        material.SetColor(HALO_COLOR_PROPERTY, halo);
        material.SetFloat(FLAME_WIDTH_PROPERTY, halfWidth);
        material.SetFloat(FLAME_HEIGHT_PROPERTY, height);
        material.SetFloat(HALO_RADIUS_PROPERTY, haloRadius);
        material.SetFloat(HALO_STRENGTH_PROPERTY, haloStrength);
        material.SetFloat(INTENSITY_PROPERTY, intensity);
        material.SetFloat(FLICKER_SPEED_PROPERTY, flickerSpeed);
        material.SetFloat(FLICKER_PROPERTY, flicker);
        EditorUtility.SetDirty(material);
    }

    private static void EnsureFolder(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
        }
    }
}
