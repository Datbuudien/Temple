using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Ve ban do phang kieu ban do dan duong cho 1 khu (goi tu MinimapBuilder, cac khu khac da tat tam):
// - Duong di duoc: NavMesh dung tu collider cua model, chi giu cac vung noi toi 1 pad / cong (bo mai, dinh tuong, mat ban)
// - Phan con lai: ban tia tu tren xuong, cao hon mat dat xung quanh = cong trinh, trung vat lieu la cay = cay, thap = dat / vuon
// - Trong den chinh tia bat dau duoi mai: cho khong di duoc ma thap = tuong (tia xuyen qua long tuong), cao = ban tho / do dac
public static class MinimapPainter
{
    public sealed class Request
    {
        public GameObject Model;
        public Vector2 Center;
        public float Size;
        public float RayTop;
        public float RayBottom;
        public bool IsInterior;
        public float FloorHeight;
        public List<Vector3> Seeds;
        public string Path;
    }

    private const byte OUTSIDE = 0;
    private const byte GROUND = 1;
    private const byte TREE = 2;
    private const byte STRUCTURE = 3;
    private const byte FURNITURE = 4;
    private const byte WALL = 5;
    private const byte WALK = 6;

    private const float GROUNDS_CELL = 0.12f;
    private const float INTERIOR_CELL = 0.03f;
    private const int MIN_PIXELS = 256;
    private const int MAX_PIXELS = 1024;

    // Nguoi tham quan: than 0.2 m, cao 1.6 m, buoc qua bac 0.3 m
    private const float AGENT_RADIUS = 0.2f;
    private const float AGENT_HEIGHT = 1.6f;
    private const float AGENT_SLOPE = 35f;
    private const float AGENT_CLIMB = 0.3f;
    private const float GROUNDS_VOXEL = 0.08f;
    private const float INTERIOR_VOXEL = 0.03f;
    private const float GROUNDS_MIN_REGION = 1f;
    private const float INTERIOR_MIN_REGION = 0.2f;
    // Pad cao hon mat NavMesh mot chut (mat pad, collider san)
    private const float SEED_HEIGHT_TOLERANCE = 1.5f;
    private const float WELD_PRECISION = 100f;

    // Cao hon mat dat xung quanh bao nhieu thi tinh la cong trinh / do dac
    private const float STRUCTURE_MIN_HEIGHT = 0.8f;
    private const float FURNITURE_MIN_HEIGHT = 0.25f;
    // Mat dat = cho thap nhat trong vung nay: lon hon nha rong nhat de giua mai nha khong bi tinh la mat dat
    private const float GROUND_WINDOW_METERS = 12f;
    private const int EDGE_PIXELS = 2;
    private const string FOLIAGE_SHADER = "Wind Foliage";
    private static readonly string[] FOLIAGE_NAME_KEYS = { "leaf", "tanla", "canhcay", "labacanh" };

    private static readonly Color32[] FILL =
    {
        new Color32(28, 32, 36, 255),
        new Color32(47, 62, 52, 255),
        new Color32(58, 92, 60, 255),
        new Color32(92, 100, 110, 255),
        new Color32(120, 98, 76, 255),
        new Color32(60, 64, 70, 255),
        new Color32(196, 199, 201, 255),
    };

    private static readonly Color32[] EDGE =
    {
        new Color32(28, 32, 36, 255),
        new Color32(47, 62, 52, 255),
        new Color32(72, 110, 74, 255),
        new Color32(140, 148, 158, 255),
        new Color32(160, 136, 110, 255),
        new Color32(100, 106, 114, 255),
        new Color32(150, 154, 158, 255),
    };

    private sealed class FoliageLookup
    {
        public int[] SubmeshStarts;
        public bool[] IsFoliage;
    }

    public static string Paint(Request request)
    {
        float cellTarget = request.IsInterior ? INTERIOR_CELL : GROUNDS_CELL;
        int pixels = Mathf.Clamp(Mathf.CeilToInt(request.Size / cellTarget), MIN_PIXELS, MAX_PIXELS);
        float cell = request.Size / pixels;
        Vector2 origin = request.Center - Vector2.one * (request.Size * 0.5f);
        Physics.SyncTransforms();

        bool[] walk = BuildWalkable(request, pixels, cell, origin, out string navNote);
        float[] heights = new float[pixels * pixels];
        bool[] foliage = new bool[pixels * pixels];
        CastHeights(request, pixels, cell, origin, heights, foliage);
        float[] ground = request.IsInterior ? null : MinFilter(heights, pixels, Mathf.CeilToInt(GROUND_WINDOW_METERS / cell));
        byte[] classes = Classify(request, walk, heights, foliage, ground);

        Texture2D texture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false);
        texture.SetPixels32(Colorize(classes, pixels));
        texture.Apply();
        File.WriteAllBytes(request.Path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        return $"{pixels} px, {cell * 100f:F0} cm/px, {navNote}";
    }

    private static bool[] BuildWalkable(Request request, int pixels, float cell, Vector2 origin, out string note)
    {
        bool[] walk = new bool[pixels * pixels];
        NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
        settings.agentRadius = AGENT_RADIUS;
        settings.agentHeight = AGENT_HEIGHT;
        settings.agentSlope = AGENT_SLOPE;
        settings.agentClimb = AGENT_CLIMB;
        settings.overrideVoxelSize = true;
        settings.voxelSize = request.IsInterior ? INTERIOR_VOXEL : GROUNDS_VOXEL;
        settings.minRegionArea = request.IsInterior ? INTERIOR_MIN_REGION : GROUNDS_MIN_REGION;

        float height = request.RayTop - request.RayBottom;
        Bounds bounds = new Bounds(new Vector3(request.Center.x, request.RayBottom + height * 0.5f, request.Center.y),
            new Vector3(request.Size, height, request.Size));
        List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
        NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
        if (data == null)
        {
            note = "no walkable area (NavMesh build failed)";
            return walk;
        }

        NavMeshTriangulation triangulation;
        NavMeshDataInstance instance = NavMesh.AddNavMeshData(data);
        try
        {
            triangulation = NavMesh.CalculateTriangulation();
        }
        finally
        {
            instance.Remove();
            Object.DestroyImmediate(data);
        }

        Vector3[] vertices = triangulation.vertices;
        int[] indices = triangulation.indices;
        int[] component = FindComponents(vertices, indices);
        HashSet<int> kept = FindSeededComponents(vertices, indices, component, request.Seeds);
        int keptTriangles = 0;
        for (int triangle = 0; triangle < indices.Length / 3; triangle++)
        {
            if (kept.Count > 0 && !kept.Contains(component[triangle]))
            {
                continue;
            }

            keptTriangles++;
            Rasterize(walk, pixels, cell, origin, vertices[indices[triangle * 3]], vertices[indices[triangle * 3 + 1]], vertices[indices[triangle * 3 + 2]]);
        }

        // NavMesh lui vao cach tuong dung bang than nguoi: noi ra lai de duong di sat mep tuong nhu that
        Dilate(walk, pixels, Mathf.CeilToInt(AGENT_RADIUS / cell));
        note = kept.Count > 0
            ? $"{keptTriangles} of {indices.Length / 3} walkable triangles reach a pad"
            : $"no pad on the walkable area, all {indices.Length / 3} triangles kept";
        return walk;
    }

    // Nhom tam giac noi nhau qua dinh chung (dinh trung vi tri o cac tile khac nhau duoc gop)
    private static int[] FindComponents(Vector3[] vertices, int[] indices)
    {
        Dictionary<Vector3Int, int> welded = new Dictionary<Vector3Int, int>();
        int[] weldedIndex = new int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3Int key = Vector3Int.RoundToInt(vertices[i] * WELD_PRECISION);
            if (!welded.TryGetValue(key, out int id))
            {
                id = welded.Count;
                welded.Add(key, id);
            }

            weldedIndex[i] = id;
        }

        int[] parent = new int[welded.Count];
        for (int i = 0; i < parent.Length; i++)
        {
            parent[i] = i;
        }

        for (int i = 0; i < indices.Length; i += 3)
        {
            Union(parent, weldedIndex[indices[i]], weldedIndex[indices[i + 1]]);
            Union(parent, weldedIndex[indices[i]], weldedIndex[indices[i + 2]]);
        }

        int[] component = new int[indices.Length / 3];
        for (int triangle = 0; triangle < component.Length; triangle++)
        {
            component[triangle] = Find(parent, weldedIndex[indices[triangle * 3]]);
        }

        return component;
    }

    private static HashSet<int> FindSeededComponents(Vector3[] vertices, int[] indices, int[] component, List<Vector3> seeds)
    {
        HashSet<int> kept = new HashSet<int>();
        foreach (Vector3 seed in seeds)
        {
            int best = -1;
            float bestGap = SEED_HEIGHT_TOLERANCE;
            for (int triangle = 0; triangle < indices.Length / 3; triangle++)
            {
                Vector3 a = vertices[indices[triangle * 3]];
                Vector3 b = vertices[indices[triangle * 3 + 1]];
                Vector3 c = vertices[indices[triangle * 3 + 2]];
                if (!TryBarycentric(new Vector2(seed.x, seed.z), a, b, c, out Vector3 weights))
                {
                    continue;
                }

                float surface = a.y * weights.x + b.y * weights.y + c.y * weights.z;
                float gap = Mathf.Abs(seed.y - surface);
                if (gap < bestGap)
                {
                    bestGap = gap;
                    best = triangle;
                }
            }

            if (best >= 0)
            {
                kept.Add(component[best]);
            }
        }

        return kept;
    }

    private static void Rasterize(bool[] walk, int pixels, float cell, Vector2 origin, Vector3 a, Vector3 b, Vector3 c)
    {
        int minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - origin.x) / cell));
        int maxX = Mathf.Min(pixels - 1, Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) - origin.x) / cell));
        int minY = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) - origin.y) / cell));
        int maxY = Mathf.Min(pixels - 1, Mathf.FloorToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) - origin.y) / cell));
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 point = origin + new Vector2((x + 0.5f) * cell, (y + 0.5f) * cell);
                if (TryBarycentric(point, a, b, c, out Vector3 _))
                {
                    walk[y * pixels + x] = true;
                }
            }
        }
    }

    private static bool TryBarycentric(Vector2 point, Vector3 a, Vector3 b, Vector3 c, out Vector3 weights)
    {
        weights = Vector3.zero;
        float denominator = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
        if (Mathf.Abs(denominator) < 1e-8f)
        {
            return false;
        }

        float wa = ((b.z - c.z) * (point.x - c.x) + (c.x - b.x) * (point.y - c.z)) / denominator;
        float wb = ((c.z - a.z) * (point.x - c.x) + (a.x - c.x) * (point.y - c.z)) / denominator;
        float wc = 1f - wa - wb;
        const float EPSILON = -1e-4f;
        if (wa < EPSILON || wb < EPSILON || wc < EPSILON)
        {
            return false;
        }

        weights = new Vector3(wa, wb, wc);
        return true;
    }

    private static void Dilate(bool[] cells, int pixels, int steps)
    {
        for (int step = 0; step < steps; step++)
        {
            bool[] source = (bool[])cells.Clone();
            for (int y = 0; y < pixels; y++)
            {
                for (int x = 0; x < pixels; x++)
                {
                    int index = y * pixels + x;
                    if (source[index])
                    {
                        continue;
                    }

                    cells[index] = (x > 0 && source[index - 1]) || (x < pixels - 1 && source[index + 1])
                        || (y > 0 && source[index - pixels]) || (y < pixels - 1 && source[index + pixels]);
                }
            }
        }
    }

    private static void CastHeights(Request request, int pixels, float cell, Vector2 origin, float[] heights, bool[] foliage)
    {
        Dictionary<Collider, FoliageLookup> cache = new Dictionary<Collider, FoliageLookup>();
        float distance = request.RayTop - request.RayBottom;
        try
        {
            for (int y = 0; y < pixels; y++)
            {
                if (y % 32 == 0)
                {
                    EditorUtility.DisplayProgressBar("Build Minimap", $"Mapping {request.Model.name}", (float)y / pixels);
                }

                for (int x = 0; x < pixels; x++)
                {
                    int index = y * pixels + x;
                    Vector3 start = new Vector3(origin.x + (x + 0.5f) * cell, request.RayTop, origin.y + (y + 0.5f) * cell);
                    if (!Physics.Raycast(start, Vector3.down, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore))
                    {
                        heights[index] = float.NaN;
                        continue;
                    }

                    heights[index] = hit.point.y;
                    foliage[index] = IsFoliage(hit, cache);
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // Collider dat tren cung object voi renderer (muc LOD tho nhat): tam giac trung -> submesh -> vat lieu
    private static bool IsFoliage(RaycastHit hit, Dictionary<Collider, FoliageLookup> cache)
    {
        if (!cache.TryGetValue(hit.collider, out FoliageLookup lookup))
        {
            lookup = CreateLookup(hit.collider);
            cache.Add(hit.collider, lookup);
        }

        if (lookup == null)
        {
            return false;
        }

        int submesh = 0;
        for (int i = 1; i < lookup.SubmeshStarts.Length; i++)
        {
            if (hit.triangleIndex >= lookup.SubmeshStarts[i])
            {
                submesh = i;
            }
        }

        return submesh < lookup.IsFoliage.Length && lookup.IsFoliage[submesh];
    }

    private static FoliageLookup CreateLookup(Collider collider)
    {
        Renderer renderer = collider.GetComponent<Renderer>();
        MeshCollider meshCollider = collider as MeshCollider;
        if (renderer == null || meshCollider == null || meshCollider.sharedMesh == null)
        {
            return null;
        }

        Mesh mesh = meshCollider.sharedMesh;
        Material[] materials = renderer.sharedMaterials;
        FoliageLookup lookup = new FoliageLookup
        {
            SubmeshStarts = new int[mesh.subMeshCount],
            IsFoliage = new bool[mesh.subMeshCount],
        };
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            lookup.SubmeshStarts[i] = mesh.GetSubMesh(i).indexStart / 3;
            lookup.IsFoliage[i] = i < materials.Length && IsFoliageMaterial(materials[i]);
        }

        return lookup;
    }

    private static bool IsFoliageMaterial(Material material)
    {
        if (material == null)
        {
            return false;
        }

        if (material.shader != null && material.shader.name.Contains(FOLIAGE_SHADER))
        {
            return true;
        }

        string materialName = material.name.ToLowerInvariant();
        foreach (string key in FOLIAGE_NAME_KEYS)
        {
            if (materialName.Contains(key))
            {
                return true;
            }
        }

        return false;
    }

    // Gia tri nho nhat trong o vuong (2 * radius + 1) quanh moi o, bo qua o khong trung gi
    private static float[] MinFilter(float[] values, int pixels, int radius)
    {
        float[] rows = new float[values.Length];
        float[] result = new float[values.Length];
        for (int y = 0; y < pixels; y++)
        {
            for (int x = 0; x < pixels; x++)
            {
                float lowest = float.PositiveInfinity;
                for (int dx = Mathf.Max(0, x - radius); dx <= Mathf.Min(pixels - 1, x + radius); dx++)
                {
                    float value = values[y * pixels + dx];
                    if (value < lowest)
                    {
                        lowest = value;
                    }
                }

                rows[y * pixels + x] = lowest;
            }
        }

        for (int y = 0; y < pixels; y++)
        {
            for (int x = 0; x < pixels; x++)
            {
                float lowest = float.PositiveInfinity;
                for (int dy = Mathf.Max(0, y - radius); dy <= Mathf.Min(pixels - 1, y + radius); dy++)
                {
                    float value = rows[dy * pixels + x];
                    if (value < lowest)
                    {
                        lowest = value;
                    }
                }

                result[y * pixels + x] = lowest;
            }
        }

        return result;
    }

    private static byte[] Classify(Request request, bool[] walk, float[] heights, bool[] foliage, float[] ground)
    {
        byte[] classes = new byte[walk.Length];
        for (int i = 0; i < walk.Length; i++)
        {
            float height = heights[i];
            if (walk[i])
            {
                classes[i] = WALK;
            }
            else if (float.IsNaN(height))
            {
                classes[i] = OUTSIDE;
            }
            else if (request.IsInterior)
            {
                classes[i] = height - request.FloorHeight > FURNITURE_MIN_HEIGHT ? FURNITURE : WALL;
            }
            else if (foliage[i])
            {
                classes[i] = TREE;
            }
            else
            {
                classes[i] = height - ground[i] > STRUCTURE_MIN_HEIGHT ? STRUCTURE : GROUND;
            }
        }

        return classes;
    }

    // Vien sang quanh cong trinh / do dac, vien toi quanh duong di: nhin ro ranh gioi nhu ban do dan duong
    private static Color32[] Colorize(byte[] classes, int pixels)
    {
        Color32[] colors = new Color32[classes.Length];
        for (int y = 0; y < pixels; y++)
        {
            for (int x = 0; x < pixels; x++)
            {
                int index = y * pixels + x;
                byte value = classes[index];
                colors[index] = IsOnEdge(classes, pixels, x, y, value) ? EDGE[value] : FILL[value];
            }
        }

        return colors;
    }

    private static bool IsOnEdge(byte[] classes, int pixels, int x, int y, byte value)
    {
        if (value == OUTSIDE || value == GROUND)
        {
            return false;
        }

        for (int dy = -EDGE_PIXELS; dy <= EDGE_PIXELS; dy++)
        {
            for (int dx = -EDGE_PIXELS; dx <= EDGE_PIXELS; dx++)
            {
                int nx = x + dx;
                int ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= pixels || ny >= pixels)
                {
                    continue;
                }

                if (classes[ny * pixels + nx] != value)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int Find(int[] parent, int item)
    {
        while (parent[item] != item)
        {
            parent[item] = parent[parent[item]];
            item = parent[item];
        }

        return item;
    }

    private static void Union(int[] parent, int a, int b)
    {
        int rootA = Find(parent, a);
        int rootB = Find(parent, b);
        if (rootA != rootB)
        {
            parent[rootB] = rootA;
        }
    }
}
