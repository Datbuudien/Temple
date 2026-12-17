using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Tach mesh thanh cac khoi roi (tam giac noi nhau qua dinh trung vi tri) de xoa khoi thua ma khong can mo Blender.
// Mesh goc trong .glb khong bi dong vao: tao mesh moi trong Models/Edited roi gan de len MeshFilter / MeshCollider (override tren scene).
// Muon tra lai: chuot phai field Mesh > Revert, hoac Ctrl+Z.
public class MeshPartRemoverWindow : EditorWindow
{
    private const string MENU_OPEN = "Tools/DenMau/Mesh Part Remover";
    private const string WINDOW_TITLE = "Mesh Part Remover";
    private const string UNDO_NAME = "Remove Mesh Parts";
    private const string DIALOG_OK = "OK";
    private const string DIALOG_DELETE = "Delete";
    private const string DIALOG_CANCEL = "Cancel";
    private const string MODELS_FOLDER = "Assets/_Denmau/Models";
    private const string EDITED_FOLDER_NAME = "Edited";
    private const string EDITED_FOLDER = MODELS_FOLDER + "/" + EDITED_FOLDER_NAME;
    private const string EDITED_SUFFIX = "_Edited";
    private const string ASSET_EXTENSION = ".asset";
    private const string MIXED_MATERIAL_LABEL = "Mixed materials";
    private const string NO_MATERIAL_LABEL = "No material";
    private const string HELP_TEXT =
        "Select an object with a MeshFilter. Each loose part (connected triangles) is listed below. " +
        "Tick the parts to remove, or turn on 'Click In Scene To Mark' and click them in the Scene view, then press Delete. " +
        "The .glb is not changed: a new mesh is saved in Models/Edited and assigned to this object (Ctrl+Z to undo).";
    private const string LOD_WARNING =
        "This object is one level of a LODGroup: remove the same part from the other LOD levels too.";
    private const int SUBMESH_KEY_BITS = 16;
    private const int TRIANGLE_CORNERS = 3;
    private const int EDGE_POINTS_PER_TRIANGLE = 6;
    private const int BOUNDS_CORNERS = 8;
    private const float RAY_DET_EPSILON = 1e-12f;
    private const float TOGGLE_WIDTH = 18f;
    private const float BUTTON_WIDTH = 50f;
    private const float DELETE_BUTTON_HEIGHT_LINES = 2f;

    private static readonly Color HIGHLIGHT_COLOR = Color.yellow;
    private static readonly Color MARKED_COLOR = Color.red;

    [SerializeField] private bool splitByMaterial = true;
    [SerializeField] private bool pickInScene;

    private readonly List<LoosePart> parts = new List<LoosePart>();
    private MeshFilter filter;
    private Mesh analyzedMesh;
    private Vector3[] vertices;
    private int[] triangleIndices;
    private int[] triangleSubmeshes;
    private int[] partOfTriangle;
    private int highlighted = -1;
    private string status;
    private Vector2 scroll;

    [MenuItem(MENU_OPEN)]
    private static void Open()
    {
        GetWindow<MeshPartRemoverWindow>(WINDOW_TITLE);
    }

    void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGui;
        SetTarget(GetSelectedFilter());
    }

    void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGui;
    }

    void OnSelectionChange()
    {
        MeshFilter selected = GetSelectedFilter();
        if (selected == filter)
        {
            return;
        }

        SetTarget(selected);
        Repaint();
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox(HELP_TEXT, MessageType.Info);
        if (filter == null)
        {
            EditorGUILayout.HelpBox("Select a GameObject that has a MeshFilter.", MessageType.Warning);
            return;
        }

        // Mesh doi tu ben ngoai (Ctrl+Z, Revert) thi danh sach cu khong con dung
        if (filter.sharedMesh != analyzedMesh)
        {
            Analyze();
        }

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.ObjectField("Target", filter, typeof(MeshFilter), true);
        }

        if (filter.GetComponentInParent<LODGroup>() != null)
        {
            EditorGUILayout.HelpBox(LOD_WARNING, MessageType.Warning);
        }

        EditorGUI.BeginChangeCheck();
        splitByMaterial = EditorGUILayout.Toggle("Split By Material", splitByMaterial);
        if (EditorGUI.EndChangeCheck())
        {
            Analyze();
        }

        EditorGUI.BeginChangeCheck();
        pickInScene = EditorGUILayout.Toggle("Click In Scene To Mark", pickInScene);
        if (EditorGUI.EndChangeCheck())
        {
            SceneView.RepaintAll();
        }

        if (!string.IsNullOrEmpty(status))
        {
            EditorGUILayout.HelpBox(status, MessageType.Warning);
        }

        int markedParts = 0;
        int markedTriangles = 0;
        foreach (LoosePart part in parts)
        {
            if (part.Marked)
            {
                markedParts++;
                markedTriangles += part.Triangles.Count;
            }
        }

        EditorGUILayout.LabelField("Loose Parts", $"{parts.Count} (marked {markedParts}, {markedTriangles} tris)");
        using (new EditorGUI.DisabledScope(markedParts == 0))
        {
            if (GUILayout.Button("Delete Marked Parts", GUILayout.Height(EditorGUIUtility.singleLineHeight * DELETE_BUTTON_HEIGHT_LINES)))
            {
                ConfirmAndDelete(markedParts, markedTriangles);
                GUIUtility.ExitGUI();
            }
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int i = 0; i < parts.Count; i++)
        {
            DrawPartRow(i);
        }

        EditorGUILayout.EndScrollView();
    }

    private static MeshFilter GetSelectedFilter()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            return null;
        }

        return selected.GetComponent<MeshFilter>();
    }

    private void SetTarget(MeshFilter newFilter)
    {
        filter = newFilter;
        Analyze();
        SceneView.RepaintAll();
    }

    private void DrawPartRow(int index)
    {
        LoosePart part = parts[index];
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUI.BeginChangeCheck();
            part.Marked = EditorGUILayout.Toggle(part.Marked, GUILayout.Width(TOGGLE_WIDTH));
            if (EditorGUI.EndChangeCheck())
            {
                SceneView.RepaintAll();
            }

            GUIStyle style = index == highlighted ? EditorStyles.boldLabel : EditorStyles.label;
            EditorGUILayout.LabelField(part.Label, style);
            if (GUILayout.Button("Show", GUILayout.Width(BUTTON_WIDTH)))
            {
                ShowPart(index);
            }
        }
    }

    private void ShowPart(int index)
    {
        highlighted = index;
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            view.Frame(GetWorldBounds(parts[index].LocalBounds), false);
        }

        SceneView.RepaintAll();
    }

    private void Analyze()
    {
        parts.Clear();
        highlighted = -1;
        status = null;
        vertices = null;
        triangleIndices = null;
        triangleSubmeshes = null;
        partOfTriangle = null;
        analyzedMesh = filter != null ? filter.sharedMesh : null;
        if (analyzedMesh == null)
        {
            return;
        }

        if (!analyzedMesh.isReadable)
        {
            status = "This mesh is not readable (Read/Write disabled in its importer).";
            return;
        }

        List<int> indices = new List<int>();
        List<int> submeshes = new List<int>();
        for (int submesh = 0; submesh < analyzedMesh.subMeshCount; submesh++)
        {
            if (analyzedMesh.GetTopology(submesh) != MeshTopology.Triangles)
            {
                status = "Only triangle meshes are supported.";
                return;
            }

            int[] submeshIndices = analyzedMesh.GetTriangles(submesh);
            indices.AddRange(submeshIndices);
            for (int i = 0; i < submeshIndices.Length / TRIANGLE_CORNERS; i++)
            {
                submeshes.Add(submesh);
            }
        }

        vertices = analyzedMesh.vertices;
        triangleIndices = indices.ToArray();
        triangleSubmeshes = submeshes.ToArray();
        BuildParts();
    }

    private void BuildParts()
    {
        int triangleCount = triangleSubmeshes.Length;

        // Glb tach dinh o duong may UV / normal: gop theo vi tri de 2 mat cua cung 1 khoi van noi nhau
        Dictionary<Vector3, int> weldedIds = new Dictionary<Vector3, int>();
        int[] welded = new int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            if (!weldedIds.TryGetValue(vertices[i], out int id))
            {
                id = weldedIds.Count;
                weldedIds.Add(vertices[i], id);
            }

            welded[i] = id;
        }

        int[] roots = new int[triangleCount];
        for (int i = 0; i < triangleCount; i++)
        {
            roots[i] = i;
        }

        Dictionary<long, int> firstTriangleAtCorner = new Dictionary<long, int>();
        for (int triangle = 0; triangle < triangleCount; triangle++)
        {
            long submeshKey = splitByMaterial ? triangleSubmeshes[triangle] : 0;
            for (int corner = 0; corner < TRIANGLE_CORNERS; corner++)
            {
                long key = ((long)welded[triangleIndices[triangle * TRIANGLE_CORNERS + corner]] << SUBMESH_KEY_BITS) | submeshKey;
                if (firstTriangleAtCorner.TryGetValue(key, out int other))
                {
                    Union(roots, triangle, other);
                }
                else
                {
                    firstTriangleAtCorner.Add(key, triangle);
                }
            }
        }

        Dictionary<int, LoosePart> byRoot = new Dictionary<int, LoosePart>();
        for (int triangle = 0; triangle < triangleCount; triangle++)
        {
            int root = FindRoot(roots, triangle);
            if (!byRoot.TryGetValue(root, out LoosePart part))
            {
                part = new LoosePart { Submesh = triangleSubmeshes[triangle] };
                byRoot.Add(root, part);
            }

            if (part.Submesh != triangleSubmeshes[triangle])
            {
                part.Submesh = LoosePart.MIXED_SUBMESH;
            }

            part.Triangles.Add(triangle);
        }

        parts.AddRange(byRoot.Values);
        foreach (LoosePart part in parts)
        {
            FinishPart(part);
        }

        // Khoi lon nhat len dau: khoi thua can xoa thuong de thay
        parts.Sort((a, b) => b.WorldSize.sqrMagnitude.CompareTo(a.WorldSize.sqrMagnitude));
        partOfTriangle = new int[triangleCount];
        for (int i = 0; i < parts.Count; i++)
        {
            foreach (int triangle in parts[i].Triangles)
            {
                partOfTriangle[triangle] = i;
            }
        }
    }

    private void FinishPart(LoosePart part)
    {
        Vector3[] edges = new Vector3[part.Triangles.Count * EDGE_POINTS_PER_TRIANGLE];
        Bounds bounds = new Bounds(vertices[triangleIndices[part.Triangles[0] * TRIANGLE_CORNERS]], Vector3.zero);
        for (int i = 0; i < part.Triangles.Count; i++)
        {
            int start = part.Triangles[i] * TRIANGLE_CORNERS;
            Vector3 a = vertices[triangleIndices[start]];
            Vector3 b = vertices[triangleIndices[start + 1]];
            Vector3 c = vertices[triangleIndices[start + 2]];
            bounds.Encapsulate(a);
            bounds.Encapsulate(b);
            bounds.Encapsulate(c);
            int edge = i * EDGE_POINTS_PER_TRIANGLE;
            edges[edge] = a;
            edges[edge + 1] = b;
            edges[edge + 2] = b;
            edges[edge + 3] = c;
            edges[edge + 4] = c;
            edges[edge + 5] = a;
        }

        part.Edges = edges;
        part.LocalBounds = bounds;
        part.WorldSize = GetWorldBounds(bounds).size;
        part.Label = $"{GetMaterialLabel(part.Submesh)} | {part.Triangles.Count} tris | " +
            $"{part.WorldSize.x:0.0} x {part.WorldSize.y:0.0} x {part.WorldSize.z:0.0} m";
    }

    private string GetMaterialLabel(int submesh)
    {
        if (submesh == LoosePart.MIXED_SUBMESH)
        {
            return MIXED_MATERIAL_LABEL;
        }

        MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
        if (renderer == null)
        {
            return $"Submesh {submesh}";
        }

        Material[] materials = renderer.sharedMaterials;
        if (submesh >= materials.Length || materials[submesh] == null)
        {
            return $"Submesh {submesh} ({NO_MATERIAL_LABEL})";
        }

        return $"Submesh {submesh} ({materials[submesh].name})";
    }

    private Bounds GetWorldBounds(Bounds local)
    {
        Matrix4x4 matrix = filter.transform.localToWorldMatrix;
        Bounds world = new Bounds(matrix.MultiplyPoint3x4(local.center), Vector3.zero);
        for (int i = 0; i < BOUNDS_CORNERS; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? local.min.x : local.max.x,
                (i & 2) == 0 ? local.min.y : local.max.y,
                (i & 4) == 0 ? local.min.z : local.max.z);
            world.Encapsulate(matrix.MultiplyPoint3x4(corner));
        }

        return world;
    }

    private void OnSceneGui(SceneView view)
    {
        if (filter == null || parts.Count == 0 || filter.sharedMesh != analyzedMesh)
        {
            return;
        }

        Event current = Event.current;
        if (pickInScene)
        {
            // Giu click trai cho cong cu nay, khong de Scene view doi Selection
            int controlId = GUIUtility.GetControlID(FocusType.Passive);
            if (current.type == EventType.Layout)
            {
                HandleUtility.AddDefaultControl(controlId);
            }

            if (current.type == EventType.MouseDown && current.button == 0 && !current.alt)
            {
                int picked = PickPart(HandleUtility.GUIPointToWorldRay(current.mousePosition));
                if (picked >= 0)
                {
                    parts[picked].Marked = !parts[picked].Marked;
                    highlighted = picked;
                    Repaint();
                }

                current.Use();
            }
        }

        if (current.type != EventType.Repaint)
        {
            return;
        }

        Matrix4x4 previousMatrix = Handles.matrix;
        CompareFunction previousZTest = Handles.zTest;
        Handles.matrix = filter.transform.localToWorldMatrix;
        Handles.zTest = CompareFunction.Always;
        for (int i = 0; i < parts.Count; i++)
        {
            if (!parts[i].Marked && i != highlighted)
            {
                continue;
            }

            Handles.color = parts[i].Marked ? MARKED_COLOR : HIGHLIGHT_COLOR;
            Handles.DrawLines(parts[i].Edges);
        }

        Handles.matrix = previousMatrix;
        Handles.zTest = previousZTest;
    }

    // Tinh trong khong gian the gioi: mesh glb hay co scale rat lon, tinh local thi sai so float lam truot tia
    private int PickPart(Ray ray)
    {
        Matrix4x4 matrix = filter.transform.localToWorldMatrix;
        Vector3 direction = ray.direction.normalized;
        float nearest = float.MaxValue;
        int nearestTriangle = -1;
        for (int triangle = 0; triangle < triangleSubmeshes.Length; triangle++)
        {
            int start = triangle * TRIANGLE_CORNERS;
            Vector3 a = matrix.MultiplyPoint3x4(vertices[triangleIndices[start]]);
            Vector3 b = matrix.MultiplyPoint3x4(vertices[triangleIndices[start + 1]]);
            Vector3 c = matrix.MultiplyPoint3x4(vertices[triangleIndices[start + 2]]);
            if (RayHitsTriangle(ray.origin, direction, a, b, c, out float distance) && distance < nearest)
            {
                nearest = distance;
                nearestTriangle = triangle;
            }
        }

        return nearestTriangle < 0 ? -1 : partOfTriangle[nearestTriangle];
    }

    // Moller-Trumbore, khong loai mat sau vi nhieu vat lieu glb la 2 mat
    private static bool RayHitsTriangle(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, out float distance)
    {
        distance = 0f;
        Vector3 edge1 = b - a;
        Vector3 edge2 = c - a;
        Vector3 p = Vector3.Cross(direction, edge2);
        float determinant = Vector3.Dot(edge1, p);
        if (Mathf.Abs(determinant) < RAY_DET_EPSILON)
        {
            return false;
        }

        float inverse = 1f / determinant;
        Vector3 s = origin - a;
        float u = Vector3.Dot(s, p) * inverse;
        if (u < 0f || u > 1f)
        {
            return false;
        }

        Vector3 q = Vector3.Cross(s, edge1);
        float v = Vector3.Dot(direction, q) * inverse;
        if (v < 0f || u + v > 1f)
        {
            return false;
        }

        distance = Vector3.Dot(edge2, q) * inverse;
        return distance > 0f;
    }

    private void ConfirmAndDelete(int markedParts, int markedTriangles)
    {
        Mesh source = filter.sharedMesh;
        if (source.blendShapeCount > 0)
        {
            EditorUtility.DisplayDialog(WINDOW_TITLE, "Meshes with blend shapes are not supported.", DIALOG_OK);
            return;
        }

        if (markedTriangles >= triangleSubmeshes.Length)
        {
            EditorUtility.DisplayDialog(WINDOW_TITLE, "Every part is marked: disable the GameObject instead.", DIALOG_OK);
            return;
        }

        string message = $"Remove {markedParts} part(s) ({markedTriangles} triangles) from '{filter.name}'?\n" +
            $"A new mesh is saved in {EDITED_FOLDER}. The .glb is not changed.";
        if (!EditorUtility.DisplayDialog(WINDOW_TITLE, message, DIALOG_DELETE, DIALOG_CANCEL))
        {
            return;
        }

        bool[] removeTriangle = new bool[triangleSubmeshes.Length];
        foreach (LoosePart part in parts)
        {
            if (!part.Marked)
            {
                continue;
            }

            foreach (int triangle in part.Triangles)
            {
                removeTriangle[triangle] = true;
            }
        }

        List<int> keptSubmeshes = new List<int>();
        Mesh edited = BuildMesh(source, removeTriangle, keptSubmeshes);
        string path = SaveMesh(edited);
        AssignMesh(source, edited, keptSubmeshes);
#if UNITY_EDITOR
        Debug.Log($"{nameof(MeshPartRemoverWindow)}: removed {markedParts} part(s) from '{filter.name}', saved '{path}'.", filter);
#endif
        Analyze();
    }

    private Mesh BuildMesh(Mesh source, bool[] removeTriangle, List<int> keptSubmeshes)
    {
        List<int>[] submeshIndices = new List<int>[source.subMeshCount];
        for (int i = 0; i < submeshIndices.Length; i++)
        {
            submeshIndices[i] = new List<int>();
        }

        for (int triangle = 0; triangle < removeTriangle.Length; triangle++)
        {
            if (removeTriangle[triangle])
            {
                continue;
            }

            for (int corner = 0; corner < TRIANGLE_CORNERS; corner++)
            {
                submeshIndices[triangleSubmeshes[triangle]].Add(triangleIndices[triangle * TRIANGLE_CORNERS + corner]);
            }
        }

        return MeshCompactor.Build(source, submeshIndices, false, keptSubmeshes, source.name + EDITED_SUFFIX);
    }

    private string SaveMesh(Mesh mesh)
    {
        if (!AssetDatabase.IsValidFolder(EDITED_FOLDER))
        {
            AssetDatabase.CreateFolder(MODELS_FOLDER, EDITED_FOLDER_NAME);
        }

        string fileName = filter.name;
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            fileName = fileName.Replace(invalid, '_');
        }

        string path = AssetDatabase.GenerateUniqueAssetPath($"{EDITED_FOLDER}/{fileName}{EDITED_SUFFIX}{ASSET_EXTENSION}");
        AssetDatabase.CreateAsset(mesh, path);
        AssetDatabase.SaveAssets();
        return path;
    }

    private void AssignMesh(Mesh source, Mesh edited, List<int> keptSubmeshes)
    {
        Undo.SetCurrentGroupName(UNDO_NAME);
        int undoGroup = Undo.GetCurrentGroup();

        Undo.RecordObject(filter, UNDO_NAME);
        filter.sharedMesh = edited;
        PrefabUtility.RecordPrefabInstancePropertyModifications(filter);

        // Submesh rong bi bo thi vat lieu tuong ung cung phai bo, khong thi cac vat lieu sau lech slot
        MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
        if (renderer != null && keptSubmeshes.Count != source.subMeshCount)
        {
            Material[] oldMaterials = renderer.sharedMaterials;
            List<Material> newMaterials = new List<Material>();
            foreach (int submesh in keptSubmeshes)
            {
                newMaterials.Add(submesh < oldMaterials.Length ? oldMaterials[submesh] : null);
            }

            Undo.RecordObject(renderer, UNDO_NAME);
            renderer.sharedMaterials = newMaterials.ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        // Tia teleport ban vao collider: de mesh cu thi khoi da xoa van chan tia
        foreach (MeshCollider meshCollider in filter.GetComponents<MeshCollider>())
        {
            if (meshCollider.sharedMesh != source)
            {
                continue;
            }

            Undo.RecordObject(meshCollider, UNDO_NAME);
            meshCollider.sharedMesh = edited;
            PrefabUtility.RecordPrefabInstancePropertyModifications(meshCollider);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(filter.gameObject.scene);
    }

    private static int FindRoot(int[] roots, int item)
    {
        while (roots[item] != item)
        {
            roots[item] = roots[roots[item]];
            item = roots[item];
        }

        return item;
    }

    private static void Union(int[] roots, int a, int b)
    {
        int rootA = FindRoot(roots, a);
        int rootB = FindRoot(roots, b);
        if (rootA != rootB)
        {
            roots[rootA] = rootB;
        }
    }

    private sealed class LoosePart
    {
        public const int MIXED_SUBMESH = -1;

        public readonly List<int> Triangles = new List<int>();
        public int Submesh;
        public bool Marked;
        public Bounds LocalBounds;
        public Vector3 WorldSize;
        public Vector3[] Edges;
        public string Label;
    }
}
