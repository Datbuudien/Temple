using UnityEngine;

// Lua nen va dau nhang tren cac ban tho trong den chinh: troi toi thi nen lan luot duoc thap (lech nhau theo vi tri), troi sang thi tat.
// Ngon lua / dom do la vat lieu tu ve (shader DenMau/Environment/Altar Flame, doc bien chung _AltarFire), chap chon ngay trong shader.
// Moi cap nen co 1 den point that (khong do bong) to mau do vang len ban tho. URP Forward chi cho moi luoi 4 den
// (1 danh cho den pin) -> chi bat vai den gan nguoi choi nhat; nguoi choi di bang teleport nen khong thay luc doi
public class AltarFireController : MonoBehaviour
{
    private static readonly int ALTAR_FIRE_ID = Shader.PropertyToID("_AltarFire");
    // Phai khop voi shader Altar Flame: den that cua cap nen sang cung luc voi ngon lua no di theo
    private const float PHASE_X = 1.37f;
    private const float PHASE_Z = 2.11f;
    private const float MAX_START = 0.7f;
    private const float FADE_LENGTH = 0.3f;
    // Hai den khac nhau doc 2 dong nhieu khac nhau -> khong chap chon cung nhip
    private const float NOISE_ROW_STEP = 7.31f;

    [SerializeField] private TimeOfDayController timeOfDay;
    [Tooltip("Dau nguoi choi (Main Camera cua rig): chi bat den that o cac ban tho gan diem nay.")]
    [SerializeField] private Transform player;
    [Tooltip("Cac Renderer ngon lua nen va dom nhang. Ban ngay bi tat han de khong ton GPU.")]
    [SerializeField] private Renderer[] fireRenderers;
    [Tooltip("Den point that cua tung cap nen, TAT san.")]
    [SerializeField] private Light[] fireLights;
    [Tooltip("Ngon lua ma tung den that sang theo, cung thu tu voi Fire Lights.")]
    [SerializeField] private Transform[] lightCandles;
    [Tooltip("So den that bat cung luc, toi da 3 (URP cho moi luoi 4 den, chua 1 cho den pin).")]
    [Range(1, 3)]
    [SerializeField] private int maxActiveLights = 2;
    [Tooltip("Doi troi sam bot roi moi bat dau thap nen (giay).")]
    [Min(0f)]
    [SerializeField] private float turnOnDelay = 2f;
    [Tooltip("Thoi gian tu cay nen dau tien toi khi tat ca cung chay (giay).")]
    [Min(0.1f)]
    [SerializeField] private float turnOnDuration = 6f;
    [Min(0.1f)]
    [SerializeField] private float turnOffDuration = 2f;
    [Tooltip("Do nhanh chap chon cua den that.")]
    [Min(0f)]
    [SerializeField] private float flickerSpeed = 6f;
    [Tooltip("Do sang cua den that dao dong bao nhieu phan (0.2 = +-20%).")]
    [Range(0f, 0.6f)]
    [SerializeField] private float flickerAmount = 0.2f;
    [Tooltip("Bao lau thi chon lai den gan nguoi choi mot lan (giay).")]
    [Min(0.02f)]
    [SerializeField] private float relocateInterval = 0.25f;

    private float[] baseIntensities;
    private bool[] isNearPlayer;
    private float level;
    private float targetLevel;
    private float delayRemaining;
    private float nextRelocateTime;

    void Awake()
    {
        if (timeOfDay == null || player == null || fireRenderers == null || fireLights == null || lightCandles == null
            || lightCandles.Length != fireLights.Length)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(AltarFireController)} on '{name}' needs Time Of Day, Player, Fire Renderers, Fire Lights and Light Candles (one per fire light) assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        baseIntensities = new float[fireLights.Length];
        isNearPlayer = new bool[fireLights.Length];
        for (int i = 0; i < fireLights.Length; i++)
        {
            baseIntensities[i] = fireLights[i] != null ? fireLights[i].intensity : 0f;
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
        targetLevel = timeOfDay.Current == TimeOfDay.Evening ? 1f : 0f;
        delayRemaining = 0f;
        RelocateLights();
        SetLevel(targetLevel);
    }

    void OnDisable()
    {
        if (baseIntensities == null)
        {
            return;
        }

        timeOfDay.TimeOfDayChanged -= OnTimeOfDayChanged;
        SetLevel(0f);
    }

    void Update()
    {
        if (level <= 0f && targetLevel <= 0f)
        {
            return;
        }

        if (Time.time >= nextRelocateTime)
        {
            nextRelocateTime = Time.time + relocateInterval;
            RelocateLights();
        }

        // Lua dang chay on dinh hoac dang doi thap: den that van phai chap chon
        if (delayRemaining > 0f || Mathf.Approximately(level, targetLevel))
        {
            delayRemaining -= Time.deltaTime;
            RefreshLights();
            return;
        }

        float duration = targetLevel > level ? turnOnDuration : turnOffDuration;
        SetLevel(Mathf.MoveTowards(level, targetLevel, Time.deltaTime / duration));
    }

    private void OnTimeOfDayChanged(TimeOfDay newTimeOfDay)
    {
        targetLevel = newTimeOfDay == TimeOfDay.Evening ? 1f : 0f;
        delayRemaining = targetLevel > level ? turnOnDelay : 0f;
    }

    private void SetLevel(float value)
    {
        bool wasVisible = level > 0f;
        bool isVisible = value > 0f;
        level = value;
        Shader.SetGlobalFloat(ALTAR_FIRE_ID, level);
        if (wasVisible != isVisible || !isVisible)
        {
            foreach (Renderer fireRenderer in fireRenderers)
            {
                if (fireRenderer != null)
                {
                    fireRenderer.enabled = isVisible;
                }
            }
        }

        RefreshLights();
    }

    private void RefreshLights()
    {
        for (int i = 0; i < fireLights.Length; i++)
        {
            Light fireLight = fireLights[i];
            // Luc thoat Play den / ngon lua co the bi huy truoc OnDisable
            if (fireLight == null)
            {
                continue;
            }

            float candleLevel = isNearPlayer[i] && lightCandles[i] != null ? GetCandleLevel(lightCandles[i].position) : 0f;
            float flicker = 1f + flickerAmount * (Mathf.PerlinNoise(Time.time * flickerSpeed, i * NOISE_ROW_STEP) * 2f - 1f);
            fireLight.intensity = baseIntensities[i] * candleLevel * flicker;
            // Ban ngay tat han: den cuong do 0 van bi tinh tren tung pixel
            fireLight.enabled = candleLevel > 0f;
        }
    }

    // Chon maxActiveLights den gan nguoi choi nhat; it den nen do 2 vong lap long nhau la du
    private void RelocateLights()
    {
        for (int i = 0; i < isNearPlayer.Length; i++)
        {
            isNearPlayer[i] = false;
        }

        Vector3 playerPosition = player.position;
        int count = Mathf.Min(maxActiveLights, fireLights.Length);
        for (int picked = 0; picked < count; picked++)
        {
            int nearest = -1;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < fireLights.Length; i++)
            {
                if (isNearPlayer[i] || fireLights[i] == null)
                {
                    continue;
                }

                float distance = (fireLights[i].transform.position - playerPosition).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = i;
                }
            }

            if (nearest < 0)
            {
                return;
            }

            isNearPlayer[nearest] = true;
        }
    }

    private float GetCandleLevel(Vector3 candlePosition)
    {
        float start = Mathf.Repeat(candlePosition.x * PHASE_X + candlePosition.z * PHASE_Z, 1f) * MAX_START;
        float t = Mathf.Clamp01((level - start) / FADE_LENGTH);
        return t * t * (3f - 2f * t);
    }
}
