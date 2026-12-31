using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// He hat la cua Test_3D: la roi tu tan cay (co dinh) va la luot tren san (di theo nguoi choi).
// Khac Test_3D: moi cay lon 1 he nho thay vi 1 he dai cho ca hang cay. So hat it va khong do bong de nhe cho Quest
public static class LeafParticleBuilder
{
    private const string UNDO_NAME = "Leaf Particles";
    private const string MATERIAL_PATH = "Assets/_Denmau/Materials/M_LeafParticle.mat";
    private const string QUAD_MESH = "Quad.fbx";
    private const string ROOT_NAME = "WindLeaves";
    private const string FALLING_NAME_FORMAT = "FallingLeaves_{0:00}";
    private const string FOLLOWER_NAME = "AroundPlayer";
    private const float FULL_TURN = Mathf.PI * 2f;

    // Nguoi dung thay la roi nhieu qua: giam 30% (18/12/2026) roi them 30% (21/12/2026), ban dau 30 hat / 2.5 hat moi giay
    private const int FALLING_MAX_PARTICLES = 15;
    private const float FALLING_RATE = 1.225f;
    private const string GROUND_NAME = "GroundLeaves";
    private const int GROUND_MAX_PARTICLES = 15;
    private const float GROUND_RATE = 1.96f;
    private const float GROUND_LIFETIME = 7f;
    private const float MIN_FALL_SPEED = 0.7f;
    private const float MAX_FALL_SPEED = 1.1f;
    // La sinh o nua duoi tan cay: sinh tren ngon thi bi tan la che mat
    private const float CROWN_LEVEL = 0.6f;
    private const float CROWN_THICKNESS = 0.3f;
    private const float CROWN_WIDTH = 0.8f;

    public static string Build(AmbienceTrees trees, Transform player, Bounds indoorArea)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (material == null)
        {
            return $"skipped, '{MATERIAL_PATH}' not found.";
        }

        Transform root = AmbienceSetupMenu.RecreateRoot(player.gameObject.scene, ROOT_NAME);
        for (int i = 0; i < trees.Crowns.Count; i++)
        {
            CreateFallingLeaves(root, string.Format(FALLING_NAME_FORMAT, i + 1), trees.Crowns[i], material);
        }

        GameObject follower = new GameObject(FOLLOWER_NAME);
        follower.transform.SetParent(root, false);
        follower.transform.position = player.position;
        ParticleSystem[] systems = { CreateGroundLeaves(follower.transform, material) };
        SerializedObject serialized = new SerializedObject(follower.AddComponent<PlayerParticleFollower>());
        AmbienceSetupMenu.AssignArray(serialized, "systems", systems);
        serialized.FindProperty("player").objectReferenceValue = player;
        serialized.FindProperty("indoorArea").boundsValue = indoorArea;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return $"leaves fall from {trees.Crowns.Count} trees and slide on the ground around the player.";
    }

    private static void CreateFallingLeaves(Transform root, string objectName, Bounds crown, Material material)
    {
        float height = crown.size.y * CROWN_LEVEL;
        // Song vua du de cham dat roi bien mat, khong bay xuyen xuong duoi san
        float lifetime = height / ((MIN_FALL_SPEED + MAX_FALL_SPEED) * 0.5f);
        ParticleSystem system = CreateSystem(root, objectName, FALLING_MAX_PARTICLES, lifetime, FALLING_RATE);
        system.transform.position = new Vector3(crown.center.x, crown.min.y + height, crown.center.z);
        SetLeafLook(system, material, 0.12f, 0.2f);
        SetBox(system, new Vector3(crown.size.x * CROWN_WIDTH, crown.size.y * CROWN_THICKNESS, crown.size.z * CROWN_WIDTH));
        SetVelocity(system, new Vector3(0.3f, -MAX_FALL_SPEED, 0f), new Vector3(0.9f, -MIN_FALL_SPEED, 0.4f));
        AddNoise(system, 0.5f, 0.35f);
    }

    private static ParticleSystem CreateGroundLeaves(Transform parent, Material material)
    {
        ParticleSystem system = CreateSystem(parent, GROUND_NAME, GROUND_MAX_PARTICLES, GROUND_LIFETIME, GROUND_RATE);
        system.transform.localPosition = Vector3.up * 0.12f;
        SetLeafLook(system, material, 0.1f, 0.16f);
        SetBox(system, new Vector3(16f, 0.12f, 16f));
        SetVelocity(system, new Vector3(0.5f, 0f, 0.1f), new Vector3(1.4f, 0f, 0.6f));
        return system;
    }

    // Chi doi so hat cua cac he la dang co trong scene, khong dung lai (dung lai thi phai chay Setup Ambience, mat bo mau Morning)
    public static string ApplyAmounts(Scene scene)
    {
        GameObject root = null;
        foreach (GameObject sceneRoot in scene.GetRootGameObjects())
        {
            if (sceneRoot.name == ROOT_NAME)
            {
                root = sceneRoot;
            }
        }

        if (root == null)
        {
            return $"Leaves: '{ROOT_NAME}' not found, skipped.";
        }

        int count = 0;
        foreach (ParticleSystem system in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            bool isGround = system.name == GROUND_NAME;
            Undo.RecordObject(system, UNDO_NAME);
            ParticleSystem.MainModule main = system.main;
            main.maxParticles = isGround ? GROUND_MAX_PARTICLES : FALLING_MAX_PARTICLES;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = isGround ? GROUND_RATE : FALLING_RATE;
            count++;
        }

        return $"Leaves: {count} systems now {FALLING_RATE} (falling) / {GROUND_RATE} (ground) leaves per second.";
    }

    private static ParticleSystem CreateSystem(Transform parent, string objectName, int maxParticles, float lifetime, float rate)
    {
        GameObject systemObject = new GameObject(objectName);
        systemObject.transform.SetParent(parent, false);
        ParticleSystem system = systemObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = lifetime;
        main.startSpeed = 0f;
        main.maxParticles = maxParticles;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        // Ra ngoai tam nhin thi ngung tinh
        main.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = rate;

        ParticleSystemRenderer renderer = systemObject.GetComponent<ParticleSystemRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return system;
    }

    private static void SetBox(ParticleSystem system, Vector3 size)
    {
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = size;
    }

    private static void SetVelocity(ParticleSystem system, Vector3 min, Vector3 max)
    {
        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(min.x, max.x);
        velocity.y = new ParticleSystem.MinMaxCurve(min.y, max.y);
        velocity.z = new ParticleSystem.MinMaxCurve(min.z, max.z);
    }

    private static void SetLeafLook(ParticleSystem system, Material material, float minSize, float maxSize)
    {
        ParticleSystem.MainModule main = system.main;
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, FULL_TURN);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, FULL_TURN);
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, FULL_TURN);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.36f, 0.45f, 0.14f), new Color(0.62f, 0.42f, 0.14f));

        ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
        rotation.enabled = true;
        rotation.separateAxes = true;
        rotation.x = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
        rotation.y = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
        rotation.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

        // La cat theo alpha nen khong mo dan duoc -> phong to luc sinh, thu nho luc mat, khong hien / mat dot ngot
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.08f, 1f), new Keyframe(0.92f, 1f), new Keyframe(1f, 0f)));

        ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = Resources.GetBuiltinResource<Mesh>(QUAD_MESH);
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.sharedMaterial = material;
    }

    private static void AddNoise(ParticleSystem system, float strength, float frequency)
    {
        ParticleSystem.NoiseModule noise = system.noise;
        noise.enabled = true;
        noise.strength = strength;
        noise.frequency = frequency;
        noise.quality = ParticleSystemNoiseQuality.Low;
    }
}
