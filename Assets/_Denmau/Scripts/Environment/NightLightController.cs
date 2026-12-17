using UnityEngine;

// Den dem cua khuon vien: troi toi thi cac cot den sang dan, moi den lech nhau mot chut (giong Test_3D).
// Anh sang quanh bong den / tren dat la vat lieu phat sang gia (shader DenMau/Environment/Night Glow, doc bien chung _NightGlow).
// San va tuong la luoi rat lon, URP Forward chi cho moi luoi 4 den that (1 danh cho den pin) -> chi co vai den that,
// chung tu nhay toi cot den gan nguoi choi nhat. Nguoi choi di bang teleport nen khong thay luc doi cho.
// Cot dang co den that thi tat vung sang gia tren dat: no cong them sang nen se xoa mat bong do.
// Component nay cung dat _NightGlow cho co bay (sang theo den luc toi)
public class NightLightController : MonoBehaviour
{
    private static readonly int NIGHT_GLOW_ID = Shader.PropertyToID("_NightGlow");
    private const int NO_LAMP = -1;
    // Phai khop voi GetLampLevel trong NightLevel.hlsl: den that va quang sang gia cua cung 1 cot phai len cung luc
    private const float PHASE_X = 0.137f;
    private const float PHASE_Z = 0.211f;
    private const float MAX_START = 0.7f;
    private const float FADE_LENGTH = 0.3f;

    [SerializeField] private TimeOfDayController timeOfDay;
    [Tooltip("Dau nguoi choi (Main Camera cua rig): den that chon cot gan diem nay.")]
    [SerializeField] private Transform player;
    [Tooltip("Cac Renderer dung vat lieu Night Glow. Ban ngay bi tat han de khong ton GPU.")]
    [SerializeField] private Renderer[] glowRenderers;
    [Tooltip("Vi tri bong den cua tung cot (object Glow).")]
    [SerializeField] private Transform[] lampPoints;
    [Tooltip("Vung sang gia tren dat cua tung cot (object Pool), cung thu tu voi Lamp Points.")]
    [SerializeField] private Renderer[] lampPools;
    [Tooltip("Den that co do bong, toi da 3 (URP cho moi luoi 4 den, chua 1 cho den pin).")]
    [SerializeField] private Light[] realLights;
    [Tooltip("Doi troi sam bot roi den moi bat dau sang (giay).")]
    [Min(0f)]
    [SerializeField] private float turnOnDelay = 1.5f;
    [Tooltip("Thoi gian tu cot dau tien sang toi khi tat ca cung sang (giay).")]
    [Min(0.1f)]
    [SerializeField] private float turnOnDuration = 4f;
    [Min(0.1f)]
    [SerializeField] private float turnOffDuration = 2f;
    [Tooltip("Bao lau thi tim lai cot den gan nguoi choi mot lan (giay).")]
    [Min(0.02f)]
    [SerializeField] private float relocateInterval = 0.2f;

    private float[] baseIntensities;
    // Den that thu i dang dung o cot nao
    private int[] assignedLamps;
    private int[] nearestLamps;
    private float glow;
    private float targetGlow;
    private float delayRemaining;
    private float nextRelocateTime;

    void Awake()
    {
        if (timeOfDay == null || player == null || glowRenderers == null || lampPoints == null || realLights == null
            || realLights.Length == 0 || lampPoints.Length < realLights.Length || lampPools == null || lampPools.Length != lampPoints.Length)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(NightLightController)} on '{name}' needs Time Of Day, Player, Glow Renderers, Lamp Points, Lamp Pools (one per lamp point) and Real Lights assigned in the Inspector (at least one lamp per real light). Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        baseIntensities = new float[realLights.Length];
        assignedLamps = new int[realLights.Length];
        nearestLamps = new int[realLights.Length];
        for (int i = 0; i < realLights.Length; i++)
        {
            baseIntensities[i] = realLights[i].intensity;
            assignedLamps[i] = NO_LAMP;
        }
    }

    void OnEnable()
    {
        if (baseIntensities == null)
        {
            return;
        }

        timeOfDay.TimeOfDayChanged += OnTimeOfDayChanged;
        // Controller co the da dat buoi dau truoc khi component nay bat -> doc lai thay vi doi su kien
        targetGlow = timeOfDay.Current == TimeOfDay.Evening ? 1f : 0f;
        delayRemaining = 0f;
        RelocateLights();
        SetGlow(targetGlow);
    }

    void OnDisable()
    {
        if (baseIntensities == null)
        {
            return;
        }

        timeOfDay.TimeOfDayChanged -= OnTimeOfDayChanged;
        SetGlow(0f);
    }

    void Update()
    {
        if (glow <= 0f && targetGlow <= 0f)
        {
            return;
        }

        if (Time.time >= nextRelocateTime)
        {
            nextRelocateTime = Time.time + relocateInterval;
            RelocateLights();
        }

        if (Mathf.Approximately(glow, targetGlow))
        {
            return;
        }

        if (delayRemaining > 0f)
        {
            delayRemaining -= Time.deltaTime;
            return;
        }

        float duration = targetGlow > glow ? turnOnDuration : turnOffDuration;
        SetGlow(Mathf.MoveTowards(glow, targetGlow, Time.deltaTime / duration));
    }

    private void OnTimeOfDayChanged(TimeOfDay newTimeOfDay)
    {
        targetGlow = newTimeOfDay == TimeOfDay.Evening ? 1f : 0f;
        delayRemaining = targetGlow > glow ? turnOnDelay : 0f;
    }

    private void SetGlow(float value)
    {
        bool wasVisible = glow > 0f;
        bool isVisible = value > 0f;
        glow = value;
        Shader.SetGlobalFloat(NIGHT_GLOW_ID, glow);
        if (wasVisible != isVisible || !isVisible)
        {
            foreach (Renderer glowRenderer in glowRenderers)
            {
                if (glowRenderer != null)
                {
                    glowRenderer.enabled = isVisible;
                }
            }

            RefreshPools();
        }

        RefreshLightIntensities();
    }

    private void RefreshLightIntensities()
    {
        for (int i = 0; i < realLights.Length; i++)
        {
            if (realLights[i] == null)
            {
                continue;
            }

            // Luc thoat Play cac diem den co the bi huy truoc OnDisable -> coi nhu khong gan den nao
            bool hasLamp = assignedLamps[i] != NO_LAMP && lampPoints[assignedLamps[i]] != null;
            float level = hasLamp ? GetLampLevel(lampPoints[assignedLamps[i]].position) : 0f;
            realLights[i].intensity = baseIntensities[i] * level;
            // Ban ngay tat han: den cuong do 0 van bi tinh tren tung pixel
            realLights[i].enabled = level > 0f;
        }
    }

    private void RefreshPools()
    {
        for (int i = 0; i < lampPools.Length; i++)
        {
            if (lampPools[i] != null)
            {
                lampPools[i].enabled = glow > 0f && !Contains(assignedLamps, i);
            }
        }
    }

    private float GetLampLevel(Vector3 lampPosition)
    {
        float start = Mathf.Repeat(lampPosition.x * PHASE_X + lampPosition.z * PHASE_Z, 1f) * MAX_START;
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((glow - start) / FADE_LENGTH));
    }

    // Den nao dang dung o cot van con gan thi giu nguyen, chi doi cho den o cot da xa
    private void RelocateLights()
    {
        FindNearestLamps(player.position);
        bool hasChanged = false;
        for (int i = 0; i < realLights.Length; i++)
        {
            if (realLights[i] == null || Contains(nearestLamps, assignedLamps[i]))
            {
                continue;
            }

            assignedLamps[i] = TakeFreeLamp();
            realLights[i].transform.position = lampPoints[assignedLamps[i]].position;
            hasChanged = true;
        }

        if (hasChanged)
        {
            RefreshPools();
            RefreshLightIntensities();
        }
    }

    private void FindNearestLamps(Vector3 center)
    {
        for (int slot = 0; slot < nearestLamps.Length; slot++)
        {
            nearestLamps[slot] = NO_LAMP;
        }

        for (int slot = 0; slot < nearestLamps.Length; slot++)
        {
            int best = NO_LAMP;
            float bestDistance = float.MaxValue;
            for (int lamp = 0; lamp < lampPoints.Length; lamp++)
            {
                float distance = (lampPoints[lamp].position - center).sqrMagnitude;
                if (distance < bestDistance && !Contains(nearestLamps, lamp))
                {
                    best = lamp;
                    bestDistance = distance;
                }
            }

            nearestLamps[slot] = best;
        }
    }

    private int TakeFreeLamp()
    {
        foreach (int lamp in nearestLamps)
        {
            if (!Contains(assignedLamps, lamp))
            {
                return lamp;
            }
        }

        return nearestLamps[0];
    }

    private static bool Contains(int[] values, int value)
    {
        foreach (int item in values)
        {
            if (item == value && value != NO_LAMP)
            {
                return true;
            }
        }

        return false;
    }
}
