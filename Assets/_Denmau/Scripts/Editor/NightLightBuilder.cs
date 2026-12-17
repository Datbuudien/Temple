using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Den dem tren cac cot den co san trong model khuon vien, giong den duong cua Test_3D:
// quang sang gia o bong den + vung sang gia tren dat o moi cot, 2 den that co do bong nhay toi 2 cot gan nguoi choi.
// Tat ca nam duoi object goc NightLights, dieu khien boi NightLightController. Chay lai = dung lai tu dau
public static class NightLightBuilder
{
    private const string ROOT_NAME = "NightLights";
    private const string GLOW_NAME = "Glow";
    private const string POOL_NAME = "Pool";
    private const string LAMP_PREFIX = "Lamp_";
    // Cot den trong model: moi muc LOD la 1 luoi CotDienLOD*, submesh 0 = than cot, submesh 1 = can den
    private const string LAMP_RENDERER_PREFIX = "CotDien";
    private const int POLE_SUBMESH = 0;
    private const int ARM_SUBMESH = 1;
    private const string GLOW_MESH_PATH = "Assets/_Denmau/Models/NightLights/StreetLamp_Glow.asset";
    private const string POOL_MESH_PATH = "Assets/_Denmau/Models/NightLights/StreetLamp_Pool.asset";
    private const string GLOW_MATERIAL_PATH = "Assets/_Denmau/Materials/Night/M_NightGlow.mat";
    // Pipeline cua muc chat luong Mobile (Quest)
    private const string MOBILE_PIPELINE_PATH = "Assets/Settings/Mobile_RPAsset.asset";
    private const int LAMP_SHADOW_ATLAS = 2048;

    // Phan dau can cach than cot xa nhat trong khoang nay = choa den
    private const float LAMP_HEAD_LENGTH = 0.25f;
    // Goc luoi Glow nam ngay duoi mat choa den
    private const float BULB_GAP = 0.02f;
    // Nang vung sang khoi mat dat de khong bi nhap nhay
    private const float SURFACE_GAP = 0.04f;
    // Bo qua va cham ngay duoi choa (can den, tan cay) khi do mat dat
    private const float MIN_GROUND_DROP = 1.5f;
    private const float GROUND_PROBE_DEPTH = 20f;
    private const float MIN_GROUND_NORMAL_Y = 0.7f;

    // Thong so den that cua Test_3D
    private const int REAL_LIGHT_COUNT = 2;
    private const float REAL_LIGHT_INTENSITY = 45f;
    private const float REAL_LIGHT_RANGE = 18f;
    private const float REAL_LIGHT_ANGLE = 140f;
    private const float REAL_LIGHT_INNER_ANGLE = 105f;
    private const float SHADOW_STRENGTH = 0.9f;
    private const float SHADOW_NEAR_PLANE = 0.3f;
    // Bias mac dinh cua URP (1 / 1) an mat bong cua vat manh nhu cot den, lan can
    private const float SHADOW_DEPTH_BIAS = 0.4f;
    private const float SHADOW_NORMAL_BIAS = 0.15f;

    private static readonly Color WARM = new Color(1f, 0.72f, 0.38f);

    public static string Build(Scene scene, GameObject grounds, TimeOfDayController timeOfDay, Transform player)
    {
        Mesh glowMesh = AssetDatabase.LoadAssetAtPath<Mesh>(GLOW_MESH_PATH);
        Mesh poolMesh = AssetDatabase.LoadAssetAtPath<Mesh>(POOL_MESH_PATH);
        Material glowMaterial = AssetDatabase.LoadAssetAtPath<Material>(GLOW_MATERIAL_PATH);
        if (glowMesh == null || poolMesh == null || glowMaterial == null || timeOfDay == null || player == null)
        {
            return $"skipped, Time Of Day, player, {GLOW_MESH_PATH}, {POOL_MESH_PATH} or {GLOW_MATERIAL_PATH} not found.";
        }

        List<MeshRenderer> lampMeshes = FindLampMeshes(grounds.transform);
        if (lampMeshes.Count < REAL_LIGHT_COUNT)
        {
            return $"skipped, found {lampMeshes.Count} lamp posts ('{LAMP_RENDERER_PREFIX}*'), need at least {REAL_LIGHT_COUNT}.";
        }

        Transform root = AmbienceSetupMenu.RecreateRoot(scene, ROOT_NAME);
        Physics.SyncTransforms();
        List<Renderer> glowRenderers = new List<Renderer>();
        List<Transform> lampPoints = new List<Transform>();
        List<Renderer> lampPools = new List<Renderer>();
        foreach (MeshRenderer lampMesh in lampMeshes)
        {
            FindBulb(lampMesh, out Vector3 bulb, out Vector3 armDirection, out float poleBase);
            GameObject lamp = new GameObject(LAMP_PREFIX + lampMesh.transform.parent.name);
            lamp.transform.SetParent(root, false);

            // Goc luoi sang = bong den: shader va NightLightController cung lay vi tri nay de tinh pha
            MeshRenderer glow = CreateGlowObject(lamp.transform, GLOW_NAME, glowMesh, glowMaterial);
            glow.transform.SetPositionAndRotation(bulb, Quaternion.LookRotation(armDirection, Vector3.up));
            // Cung x, z voi bong den -> cung pha sang
            MeshRenderer pool = CreateGlowObject(lamp.transform, POOL_NAME, poolMesh, glowMaterial);
            pool.transform.position = new Vector3(bulb.x, FindGround(bulb, poleBase) + SURFACE_GAP, bulb.z);

            glowRenderers.Add(glow);
            lampPoints.Add(glow.transform);
            lampPools.Add(pool);
        }

        List<Light> realLights = BuildRealLights(root, lampPoints);
        SerializedObject controller = new SerializedObject(root.gameObject.AddComponent<NightLightController>());
        controller.FindProperty("timeOfDay").objectReferenceValue = timeOfDay;
        controller.FindProperty("player").objectReferenceValue = player;
        AmbienceSetupMenu.AssignArray(controller, "glowRenderers", glowRenderers);
        AmbienceSetupMenu.AssignArray(controller, "lampPoints", lampPoints);
        AmbienceSetupMenu.AssignArray(controller, "lampPools", lampPools);
        AmbienceSetupMenu.AssignArray(controller, "realLights", realLights);
        controller.ApplyModifiedPropertiesWithoutUndo();
        return $"{lampPoints.Count} lamp posts, {realLights.Count} real lights with shadows that follow the player. Lamp shadows {EnableLampShadows()}";
    }

    // Den that do bong can pipeline Mobile bat bong cho den phu (mac dinh tat)
    private static string EnableLampShadows()
    {
        UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MOBILE_PIPELINE_PATH);
        if (pipeline == null)
        {
            return $"not enabled, {MOBILE_PIPELINE_PATH} not found.";
        }

        Undo.RecordObject(pipeline, ROOT_NAME);
        pipeline.additionalLightsShadowmapResolution = LAMP_SHADOW_ATLAS;
        // URP khong cho gan truc tiep tu ngoai (internal set)
        SerializedObject serialized = new SerializedObject(pipeline);
        serialized.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        serialized.FindProperty("m_AnyShadowsSupported").boolValue = true;
        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(pipeline);
        AssetDatabase.SaveAssetIfDirty(pipeline);
        return "enabled on the Mobile pipeline.";
    }

    // 1 cot = 1 object cha chua cac muc CotDienLOD*, lay muc nhieu dinh nhat (LOD0) de do hinh
    private static List<MeshRenderer> FindLampMeshes(Transform grounds)
    {
        Dictionary<Transform, MeshRenderer> best = new Dictionary<Transform, MeshRenderer>();
        foreach (MeshRenderer renderer in grounds.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderer.name.StartsWith(LAMP_RENDERER_PREFIX) || !renderer.gameObject.activeInHierarchy)
            {
                continue;
            }

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || filter.sharedMesh.subMeshCount <= ARM_SUBMESH)
            {
                continue;
            }

            Transform post = renderer.transform.parent;
            if (!best.TryGetValue(post, out MeshRenderer current) || CountVertices(current) < filter.sharedMesh.vertexCount)
            {
                best[post] = renderer;
            }
        }

        return new List<MeshRenderer>(best.Values);
    }

    private static int CountVertices(MeshRenderer renderer)
    {
        return renderer.GetComponent<MeshFilter>().sharedMesh.vertexCount;
    }

    // Choa den = dau can xa than cot nhat; bong dat ngay duoi mat choa
    private static void FindBulb(MeshRenderer lampMesh, out Vector3 bulb, out Vector3 armDirection, out float poleBase)
    {
        Mesh mesh = lampMesh.GetComponent<MeshFilter>().sharedMesh;
        Vector3[] vertices = mesh.vertices;
        Transform meshTransform = lampMesh.transform;

        Bounds pole = GetWorldBounds(vertices, mesh.GetTriangles(POLE_SUBMESH), meshTransform);
        poleBase = pole.min.y;
        Vector2 axis = new Vector2(pole.center.x, pole.center.z);

        List<Vector3> arm = new List<Vector3>();
        foreach (int index in new HashSet<int>(mesh.GetTriangles(ARM_SUBMESH)))
        {
            arm.Add(meshTransform.TransformPoint(vertices[index]));
        }

        float reach = 0f;
        foreach (Vector3 point in arm)
        {
            reach = Mathf.Max(reach, Vector2.Distance(new Vector2(point.x, point.z), axis));
        }

        Vector3 sum = Vector3.zero;
        float bottom = float.MaxValue;
        int count = 0;
        foreach (Vector3 point in arm)
        {
            if (Vector2.Distance(new Vector2(point.x, point.z), axis) < reach - LAMP_HEAD_LENGTH)
            {
                continue;
            }

            sum += point;
            bottom = Mathf.Min(bottom, point.y);
            count++;
        }

        Vector3 head = sum / count;
        bulb = new Vector3(head.x, bottom - BULB_GAP, head.z);
        Vector3 outward = new Vector3(head.x - axis.x, 0f, head.z - axis.y);
        armDirection = outward.sqrMagnitude > 0f ? outward.normalized : Vector3.forward;
    }

    private static Bounds GetWorldBounds(Vector3[] vertices, int[] triangles, Transform meshTransform)
    {
        Bounds bounds = new Bounds(meshTransform.TransformPoint(vertices[triangles[0]]), Vector3.zero);
        foreach (int index in triangles)
        {
            bounds.Encapsulate(meshTransform.TransformPoint(vertices[index]));
        }

        return bounds;
    }

    // Mat dat cao nhat duoi bong den (collider cua model); khong co thi lay chan cot
    private static float FindGround(Vector3 bulb, float poleBase)
    {
        Vector3 start = bulb + Vector3.down * MIN_GROUND_DROP;
        float ground = float.MinValue;
        foreach (RaycastHit hit in Physics.RaycastAll(start, Vector3.down, GROUND_PROBE_DEPTH, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y >= MIN_GROUND_NORMAL_Y)
            {
                ground = Mathf.Max(ground, hit.point.y);
            }
        }

        return ground > float.MinValue ? ground : poleBase;
    }

    private static MeshRenderer CreateGlowObject(Transform parent, string objectName, Mesh mesh, Material material)
    {
        GameObject glowObject = new GameObject(objectName);
        glowObject.transform.SetParent(parent, false);
        glowObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = glowObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        // NightLightController bat khi troi toi
        renderer.enabled = false;
        return renderer;
    }

    private static List<Light> BuildRealLights(Transform root, List<Transform> lampPoints)
    {
        List<Light> lights = new List<Light>();
        for (int i = 0; i < REAL_LIGHT_COUNT; i++)
        {
            GameObject lightObject = new GameObject($"RealLight_{i + 1}");
            lightObject.transform.SetParent(root, false);
            lightObject.transform.SetPositionAndRotation(lampPoints[i].position, Quaternion.LookRotation(Vector3.down, Vector3.forward));
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = WARM;
            light.intensity = REAL_LIGHT_INTENSITY;
            light.range = REAL_LIGHT_RANGE;
            light.spotAngle = REAL_LIGHT_ANGLE;
            light.innerSpotAngle = REAL_LIGHT_INNER_ANGLE;
            light.shadows = LightShadows.Hard;
            light.shadowStrength = SHADOW_STRENGTH;
            // Bo qua choa den ngay tren bong, neu khong no che het anh sang cua chinh minh
            light.shadowNearPlane = SHADOW_NEAR_PLANE;
            light.GetUniversalAdditionalLightData().usePipelineSettings = false;
            light.shadowBias = SHADOW_DEPTH_BIAS;
            light.shadowNormalBias = SHADOW_NORMAL_BIAS;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            // NightLightController bat khi troi toi
            light.enabled = false;
            lights.Add(light);
        }

        return lights;
    }
}
