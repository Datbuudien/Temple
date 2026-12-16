using UnityEngine;

// Tieng chim hot quanh den: moi AudioSource 3D (dat tren tan cay) tu hot ngau nhien, nghi vai giay roi hot tiep.
// Buoi toi im lang, nhuong cho tieng de (NightAmbientSound)
public class BirdSongPlayer : MonoBehaviour
{
    private const int NO_CLIP = -1;

    [SerializeField] private TimeOfDayController timeOfDay;
    [Tooltip("Cac AudioSource 3D dat rai quanh den (Spatial Blend = 1, Play On Awake tat).")]
    [SerializeField] private AudioSource[] sources;
    [Tooltip("Cac tieng chim hot ngan. Moi lan hot chon ngau nhien 1 tieng, khong lap lai tieng vua hot o cung cho.")]
    [SerializeField] private AudioClip[] clips;
    [Tooltip("Nghi giua 2 lan hot o cung 1 cho (giay).")]
    [Min(0f)]
    [SerializeField] private float minInterval = 3f;
    [Min(0f)]
    [SerializeField] private float maxInterval = 9f;
    [Tooltip("Lech cao do moi lan hot (0.1 = +-10%): nghe nhu nhieu con chim khac nhau.")]
    [Range(0f, 0.5f)]
    [SerializeField] private float pitchJitter = 0.1f;
    [Tooltip("Am luong moi lan hot, ngau nhien trong khoang nay.")]
    [Range(0f, 1f)]
    [SerializeField] private float minVolume = 0.5f;
    [Range(0f, 1f)]
    [SerializeField] private float maxVolume = 1f;

    private float[] nextSongTimes;
    private int[] lastClipIndices;
    private bool isSilent;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(BirdSongPlayer)} on '{name}' needs Time Of Day, Sources and Clips assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        nextSongTimes = new float[sources.Length];
        lastClipIndices = new int[sources.Length];
        for (int i = 0; i < sources.Length; i++)
        {
            lastClipIndices[i] = NO_CLIP;
        }

        // Lech gio bat dau -> cac cho khong hot cung luc ngay khi vao scene
        ScheduleAll();
    }

    void OnEnable()
    {
        if (!HasReferences())
        {
            return;
        }

        timeOfDay.TimeOfDayChanged += OnTimeOfDayChanged;
        // Controller co the da dat buoi dau truoc khi component nay bat -> doc lai thay vi doi su kien
        ApplyTimeOfDay(timeOfDay.Current);
    }

    void OnDisable()
    {
        if (!HasReferences())
        {
            return;
        }

        timeOfDay.TimeOfDayChanged -= OnTimeOfDayChanged;
    }

    void Update()
    {
        if (isSilent)
        {
            return;
        }

        float now = Time.time;
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = sources[i];
            if (source == null || now < nextSongTimes[i])
            {
                continue;
            }

            AudioClip clip = PickClip(i);
            if (clip == null)
            {
                nextSongTimes[i] = now + maxInterval;
                continue;
            }

            source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            source.PlayOneShot(clip, Random.Range(minVolume, maxVolume));
            // Doi hot xong roi moi tinh thoi gian nghi; pitch cao thi tieng ngan lai
            nextSongTimes[i] = now + clip.length / source.pitch + Random.Range(minInterval, maxInterval);
        }
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        maxInterval = Mathf.Max(maxInterval, minInterval);
        maxVolume = Mathf.Max(maxVolume, minVolume);
    }
#endif

    private void OnTimeOfDayChanged(TimeOfDay newTimeOfDay)
    {
        ApplyTimeOfDay(newTimeOfDay);
    }

    private void ApplyTimeOfDay(TimeOfDay newTimeOfDay)
    {
        bool wasSilent = isSilent;
        isSilent = newTimeOfDay == TimeOfDay.Evening;
        if (isSilent)
        {
            // Tieng dang hot do dang thi cat luon: troi toi ma con nghe chim thi la
            foreach (AudioSource source in sources)
            {
                if (source != null)
                {
                    source.Stop();
                }
            }

            return;
        }

        if (wasSilent)
        {
            // Sang lai: hot dan dan, khong ca dan cung hot mot luc
            ScheduleAll();
        }
    }

    private void ScheduleAll()
    {
        for (int i = 0; i < nextSongTimes.Length; i++)
        {
            nextSongTimes[i] = Time.time + Random.Range(0f, maxInterval);
        }
    }

    private AudioClip PickClip(int sourceIndex)
    {
        int index = PickClipIndex(sourceIndex);
        lastClipIndices[sourceIndex] = index;
        return clips[index];
    }

    private int PickClipIndex(int sourceIndex)
    {
        int lastIndex = lastClipIndices[sourceIndex];
        if (clips.Length == 1 || lastIndex == NO_CLIP)
        {
            return Random.Range(0, clips.Length);
        }

        // Rut trong (n - 1) tieng con lai roi nhay qua tieng vua hot
        int index = Random.Range(0, clips.Length - 1);
        return index >= lastIndex ? index + 1 : index;
    }

    private bool HasReferences()
    {
        return timeOfDay != null && sources != null && sources.Length > 0 && clips != null && clips.Length > 0;
    }
}
