using System;
using UnityEngine;
using UnityEngine.Rendering;

// Chuyen dan Directional Light (huong + do dai bong), mau/cuong do/do dam bong, ambient, phan chieu va bau troi procedural
// giua Morning va Evening. VrMenuPanel goi TransitionTo.
// Den phai de Realtime: den Baked/Mixed xoay luc chay thi bong khong doi theo.
// Skybox Material cua scene phai dung shader DenMau/Sky/Procedural Sky (M_SkyProcedural), shader khac thi phan troi khong doi.
// Ambient dung che do Gradient (3 mau) thay vi nhan probe da bake nhu Test_3D: khong phu thuoc lighting da bake,
// nen ban build khong bi sai mau do doc RenderSettings.ambientProbe qua som trong Awake
public class TimeOfDayController : MonoBehaviour
{
    private static readonly int ZENITH_COLOR_ID = Shader.PropertyToID("_ZenithColor");
    private static readonly int HORIZON_COLOR_ID = Shader.PropertyToID("_HorizonColor");
    private static readonly int GROUND_COLOR_ID = Shader.PropertyToID("_GroundColor");
    private static readonly int SUN_DIRECTION_ID = Shader.PropertyToID("_SunDirection");
    private static readonly int SUN_DISC_COLOR_ID = Shader.PropertyToID("_SunDiscColor");
    private static readonly int SUN_DISC_INTENSITY_ID = Shader.PropertyToID("_SunDiscIntensity");
    private static readonly int SUN_DISC_SIZE_ID = Shader.PropertyToID("_SunDiscSize");
    private static readonly int SUN_GLOW_COLOR_ID = Shader.PropertyToID("_SunGlowColor");
    private static readonly int SUN_GLOW_INTENSITY_ID = Shader.PropertyToID("_SunGlowIntensity");
    private static readonly int CLOUD_LIT_COLOR_ID = Shader.PropertyToID("_CloudLitColor");
    private static readonly int CLOUD_SHADE_COLOR_ID = Shader.PropertyToID("_CloudShadeColor");
    private static readonly int STAR_INTENSITY_ID = Shader.PropertyToID("_StarIntensity");

    // Mau tach rieng cuong do: SetColor doi gamma -> linear tung kenh, mau HDR > 1 se bi phong dai sai
    [Serializable]
    private struct SkyPreset
    {
        public Color zenithColor;
        public Color horizonColor;
        public Color groundColor;
        [Tooltip("Mau dia mat troi (buoi toi = mat trang).")]
        public Color sunDiscColor;
        public float sunDiscIntensity;
        [Tooltip("Ban kinh dia mat troi/mat trang (do).")]
        public float sunDiscSize;
        [Tooltip("Quang sang quanh mat troi, cung lam vien may sang len.")]
        public Color sunGlowColor;
        public float sunGlowIntensity;
        public Color cloudLitColor;
        public Color cloudShadeColor;
        [Tooltip("Do sang cua sao. 0 = tat (ban ngay).")]
        public float starIntensity;

        public static SkyPreset Lerp(SkyPreset from, SkyPreset to, float t)
        {
            return new SkyPreset
            {
                zenithColor = Color.Lerp(from.zenithColor, to.zenithColor, t),
                horizonColor = Color.Lerp(from.horizonColor, to.horizonColor, t),
                groundColor = Color.Lerp(from.groundColor, to.groundColor, t),
                sunDiscColor = Color.Lerp(from.sunDiscColor, to.sunDiscColor, t),
                sunDiscIntensity = Mathf.Lerp(from.sunDiscIntensity, to.sunDiscIntensity, t),
                sunDiscSize = Mathf.Lerp(from.sunDiscSize, to.sunDiscSize, t),
                sunGlowColor = Color.Lerp(from.sunGlowColor, to.sunGlowColor, t),
                sunGlowIntensity = Mathf.Lerp(from.sunGlowIntensity, to.sunGlowIntensity, t),
                cloudLitColor = Color.Lerp(from.cloudLitColor, to.cloudLitColor, t),
                cloudShadeColor = Color.Lerp(from.cloudShadeColor, to.cloudShadeColor, t),
                starIntensity = Mathf.Lerp(from.starIntensity, to.starIntensity, t),
            };
        }
    }

    [Serializable]
    private struct LightingPreset
    {
        [Tooltip("Goc cao mat troi so voi mat dat (do). Thap = bong dai.")]
        public float sunElevation;
        [Tooltip("Huong mat troi quanh truc Y (do) = huong bong do.")]
        public float sunAzimuth;
        public Color sunColor;
        public float sunIntensity;
        [Tooltip("Do dam cua bong (0 = khong bong, 1 = den dac).")]
        [Range(0f, 1f)] public float shadowStrength;
        [Tooltip("Anh sang moi truong tu tren xuong.")]
        public Color ambientSkyColor;
        [Tooltip("Anh sang moi truong ngang tam mat: anh huong tuong trong den nhieu nhat.")]
        public Color ambientEquatorColor;
        [Tooltip("Anh sang moi truong hat tu san len.")]
        public Color ambientGroundColor;
        [Tooltip("Do manh phan chieu bau troi len vat the. Toi phai thap, khong vat bong loang se nhu tu phat sang.")]
        [Range(0f, 1f)] public float reflectionIntensity;
        public SkyPreset sky;

        // LerpAngle cho huong: mat troi di duong ngan nhat, khong quay ca vong
        public static LightingPreset Lerp(LightingPreset from, LightingPreset to, float t)
        {
            return new LightingPreset
            {
                sunElevation = Mathf.Lerp(from.sunElevation, to.sunElevation, t),
                sunAzimuth = Mathf.LerpAngle(from.sunAzimuth, to.sunAzimuth, t),
                sunColor = Color.Lerp(from.sunColor, to.sunColor, t),
                sunIntensity = Mathf.Lerp(from.sunIntensity, to.sunIntensity, t),
                shadowStrength = Mathf.Lerp(from.shadowStrength, to.shadowStrength, t),
                ambientSkyColor = Color.Lerp(from.ambientSkyColor, to.ambientSkyColor, t),
                ambientEquatorColor = Color.Lerp(from.ambientEquatorColor, to.ambientEquatorColor, t),
                ambientGroundColor = Color.Lerp(from.ambientGroundColor, to.ambientGroundColor, t),
                reflectionIntensity = Mathf.Lerp(from.reflectionIntensity, to.reflectionIntensity, t),
                sky = SkyPreset.Lerp(from.sky, to.sky, t),
            };
        }
    }

    [SerializeField] private Light sun;
    [Tooltip("Buoi ap dung khi vao scene; menu VR to sang san o nay.")]
    [SerializeField] private TimeOfDay startTimeOfDay = TimeOfDay.Morning;
    [Tooltip("Thoi gian chuyen buoi (giay). 0 = doi ngay.")]
    [Min(0f)]
    [SerializeField] private float transitionDuration = 4f;
    [Tooltip("Bong mat troi buoi sang. Soft: bong cay mem, het lom dom tren kinh.")]
    [SerializeField] private LightShadows morningSunShadows = LightShadows.Soft;
    [Tooltip("Bong mat troi buoi toi. Tren Quest URP dung chung 1 kieu loc bong cho moi den: Soft o day lam mem ca bong den cot.")]
    [SerializeField] private LightShadows eveningSunShadows = LightShadows.Hard;
    // Morning sang nhu buoi Noon cua Test_3D. Ambient = do tu chinh bau troi nay (SH) x 1.15 nhu Noon.
    // Chi khac huong nang: den quay mat ve +Z nen nang phai chieu tu phia do, giu huong Noon goc thi mat den nam trong bong
    [SerializeField] private LightingPreset morning = new LightingPreset
    {
        sunElevation = 61.5f,
        sunAzimuth = -151.5f,
        sunColor = new Color(1f, 0.965f, 0.918f),
        sunIntensity = 2.1f,
        shadowStrength = 1f,
        ambientSkyColor = new Color(0.56f, 0.67f, 0.95f),
        ambientEquatorColor = new Color(0.495f, 0.575f, 0.745f),
        ambientGroundColor = new Color(0.41f, 0.39f, 0.36f),
        reflectionIntensity = 1f,
        sky = new SkyPreset
        {
            zenithColor = new Color(0.16f, 0.4f, 0.82f),
            horizonColor = new Color(0.62f, 0.78f, 0.95f),
            groundColor = new Color(0.38f, 0.36f, 0.33f),
            sunDiscColor = new Color(1f, 0.97f, 0.92f),
            sunDiscIntensity = 10f,
            sunDiscSize = 1.3f,
            sunGlowColor = new Color(1f, 0.95f, 0.85f),
            sunGlowIntensity = 0.5f,
            cloudLitColor = Color.white,
            cloudShadeColor = new Color(0.95f, 0.96f, 0.98f),
            starIntensity = 0f,
        },
    };
    // Night cua Test_3D toi qua voi nguoi dung -> giu ban sang hon: van nhin ro canh vat khong can den pin, troi van la troi dem
    [SerializeField] private LightingPreset evening = new LightingPreset
    {
        sunElevation = 35f,
        sunAzimuth = 150f,
        sunColor = new Color(0.6f, 0.7f, 1f),
        sunIntensity = 0.5f,
        shadowStrength = 0.6f,
        ambientSkyColor = new Color(0.29f, 0.34f, 0.52f),
        ambientEquatorColor = new Color(0.36f, 0.35f, 0.44f),
        ambientGroundColor = new Color(0.24f, 0.21f, 0.23f),
        reflectionIntensity = 0.15f,
        sky = new SkyPreset
        {
            zenithColor = new Color(0.01f, 0.015f, 0.035f),
            horizonColor = new Color(0.035f, 0.05f, 0.1f),
            groundColor = new Color(0.015f, 0.015f, 0.02f),
            sunDiscColor = new Color(0.85f, 0.9f, 1f),
            sunDiscIntensity = 1.5f,
            sunDiscSize = 1.1f,
            sunGlowColor = new Color(0.4f, 0.5f, 0.8f),
            sunGlowIntensity = 0.15f,
            cloudLitColor = new Color(0.14f, 0.16f, 0.22f),
            cloudShadeColor = new Color(0.04f, 0.05f, 0.07f),
            starIntensity = 1f,
        },
    };

    private Material skyboxInstance;
    // Trang thai dang hien thi: doi buoi giua chung thi chuyen tiep tu day, khong giat ve preset cu
    private LightingPreset currentState;
    private LightingPreset transitionFrom;
    private LightingPreset transitionTo;
    private float transitionElapsed;
    private bool isTransitioning;

    public event Action<TimeOfDay> TimeOfDayChanged;

    public TimeOfDay Current { get; private set; }

    void Awake()
    {
        if (sun == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(TimeOfDayController)} on '{name}' needs the Directional Light assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        Apply(startTimeOfDay);
    }

    void Update()
    {
        if (!isTransitioning)
        {
            return;
        }

        transitionElapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(transitionElapsed / transitionDuration);
        ApplyState(LightingPreset.Lerp(transitionFrom, transitionTo, Mathf.SmoothStep(0f, 1f, progress)));
        if (progress >= 1f)
        {
            isTransitioning = false;
        }
    }

    void OnDestroy()
    {
        if (skyboxInstance != null)
        {
            Destroy(skyboxInstance);
        }
    }

    // Doi ngay, khong chuyen tiep (dung luc vao scene)
    public void Apply(TimeOfDay timeOfDay)
    {
        isTransitioning = false;
        ApplyState(GetPreset(timeOfDay));
        SetCurrent(timeOfDay);
    }

    public void TransitionTo(TimeOfDay timeOfDay)
    {
        if (!enabled || timeOfDay == Current)
        {
            return;
        }

        if (transitionDuration <= 0f)
        {
            Apply(timeOfDay);
            return;
        }

        transitionFrom = currentState;
        transitionTo = GetPreset(timeOfDay);
        transitionElapsed = 0f;
        isTransitioning = true;
        // Bao ngay de menu to sang nut vua bam, khong doi het luc chuyen
        SetCurrent(timeOfDay);
    }

    private void ApplyState(LightingPreset state)
    {
        sun.transform.rotation = Quaternion.Euler(state.sunElevation, state.sunAzimuth, 0f);
        sun.color = state.sunColor;
        sun.intensity = state.sunIntensity;
        sun.shadowStrength = state.shadowStrength;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = state.ambientSkyColor;
        RenderSettings.ambientEquatorColor = state.ambientEquatorColor;
        RenderSettings.ambientGroundColor = state.ambientGroundColor;
        RenderSettings.reflectionIntensity = state.reflectionIntensity;
        ApplySky(state.sky);
        currentState = state;
    }

    // Sua ban sao cua skybox de khong ghi de file material goc trong Editor.
    // Dia mat troi/mat trang trong shader lay huong tu chinh Directional Light -> luon khop bong do
    private void ApplySky(SkyPreset sky)
    {
        Material skybox = RenderSettings.skybox;
        if (skybox == null)
        {
            return;
        }

        if (skybox != skyboxInstance)
        {
            if (skyboxInstance != null)
            {
                Destroy(skyboxInstance);
            }

            skyboxInstance = new Material(skybox);
            RenderSettings.skybox = skyboxInstance;
        }

        skyboxInstance.SetColor(ZENITH_COLOR_ID, sky.zenithColor);
        skyboxInstance.SetColor(HORIZON_COLOR_ID, sky.horizonColor);
        skyboxInstance.SetColor(GROUND_COLOR_ID, sky.groundColor);
        skyboxInstance.SetVector(SUN_DIRECTION_ID, -sun.transform.forward);
        skyboxInstance.SetColor(SUN_DISC_COLOR_ID, sky.sunDiscColor);
        skyboxInstance.SetFloat(SUN_DISC_INTENSITY_ID, sky.sunDiscIntensity);
        skyboxInstance.SetFloat(SUN_DISC_SIZE_ID, sky.sunDiscSize);
        skyboxInstance.SetColor(SUN_GLOW_COLOR_ID, sky.sunGlowColor);
        skyboxInstance.SetFloat(SUN_GLOW_INTENSITY_ID, sky.sunGlowIntensity);
        skyboxInstance.SetColor(CLOUD_LIT_COLOR_ID, sky.cloudLitColor);
        skyboxInstance.SetColor(CLOUD_SHADE_COLOR_ID, sky.cloudShadeColor);
        skyboxInstance.SetFloat(STAR_INTENSITY_ID, sky.starIntensity);
    }

    // Doi ngay dau chuyen buoi: den cot bat / tat dan trong luc chuyen, bong chi khac o mep nen khong thay giat
    private void SetCurrent(TimeOfDay timeOfDay)
    {
        sun.shadows = timeOfDay == TimeOfDay.Evening ? eveningSunShadows : morningSunShadows;
        Current = timeOfDay;
        TimeOfDayChanged?.Invoke(timeOfDay);
    }

    private LightingPreset GetPreset(TimeOfDay timeOfDay)
    {
        return timeOfDay == TimeOfDay.Evening ? evening : morning;
    }
}
