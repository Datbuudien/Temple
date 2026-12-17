using UnityEngine;

// Tieng de keu buoi toi: cac AudioSource 3D lap vong, to dan khi troi toi va nho dan khi troi sang.
// Nguoc voi BirdSongPlayer (chim im lang buoi toi)
public class NightAmbientSound : MonoBehaviour
{
    [SerializeField] private TimeOfDayController timeOfDay;
    [Tooltip("Cac AudioSource 3D dat quanh den (Loop bat, Play On Awake tat, da gan clip).")]
    [SerializeField] private AudioSource[] sources;
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.35f;
    [Tooltip("Thoi gian to dan / nho dan (giay).")]
    [Min(0.1f)]
    [SerializeField] private float fadeDuration = 4f;
    [Tooltip("Cao do moi nguon chon ngau nhien trong khoang nay: cac vong lap troi lech nhau theo thoi gian, khong nghe ra nhip lap chung.")]
    [Range(0.5f, 1.5f)]
    [SerializeField] private float minPitch = 0.95f;
    [Range(0.5f, 1.5f)]
    [SerializeField] private float maxPitch = 1.05f;

    private float level;
    private float targetLevel;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(NightAmbientSound)} on '{name}' needs Time Of Day and Sources assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
        }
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
        targetLevel = 0f;
        SetLevel(0f);
    }

    void Update()
    {
        if (Mathf.Approximately(level, targetLevel))
        {
            return;
        }

        SetLevel(Mathf.MoveTowards(level, targetLevel, Time.deltaTime / fadeDuration));
    }

    private void OnTimeOfDayChanged(TimeOfDay newTimeOfDay)
    {
        ApplyTimeOfDay(newTimeOfDay);
    }

    private void ApplyTimeOfDay(TimeOfDay newTimeOfDay)
    {
        targetLevel = newTimeOfDay == TimeOfDay.Evening ? 1f : 0f;
    }

    private void SetLevel(float value)
    {
        bool wasPlaying = level > 0f;
        bool shouldPlay = value > 0f;
        level = value;
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = sources[i];
            if (source == null)
            {
                continue;
            }

            source.volume = volume * level;
            if (shouldPlay && !wasPlaying)
            {
                // Cung 1 clip o nhieu cho: diem bat dau va cao do ngau nhien de khong keu dong loat,
                // va moi toi nghe khac nhau thay vi lap y het
                source.pitch = Random.Range(minPitch, maxPitch);
                // Dung so mau (int, can tren khong lay) de khong bao gio tua toi dung cuoi clip
                source.timeSamples = source.clip != null ? Random.Range(0, source.clip.samples) : 0;
                source.Play();
            }
            else if (!shouldPlay)
            {
                // Buoi sang dung han, khong de phat am luong 0
                source.Stop();
            }
        }
    }

    private bool HasReferences()
    {
        return timeOfDay != null && sources != null && sources.Length > 0;
    }
}
