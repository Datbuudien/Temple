using System;
using UnityEngine;

// Thuyet minh ve ngoi den, bat / tat tu menu nut A (VrMenuPanel). Dang thuyet minh thi tat tieng moi am thanh moi truong
// (chim, de...) cho nghe ro; tat thuyet minh hoac nghe het thi tieng moi truong tro lai.
// Dung mute chu khong Stop: BirdSongPlayer / NightAmbientSound van tu chay theo buoi, chi la khong nghe thay.
// Tu phat 1 lan khi khach xong bang huong dan (dang doc huong dan thi khong nghe chong); mo lai huong dan tu menu thi khong phat lai
public class NarrationPlayer : MonoBehaviour
{
    [Tooltip("AudioSource 2D chua file thuyet minh.")]
    [SerializeField] private AudioSource narrationSource;
    [Tooltip("Moi AudioSource moi truong can tat tieng khi thuyet minh. Dung lai am thanh (Setup Ambience...) thi chay lai menu Setup Visitor Guide.")]
    [SerializeField] private AudioSource[] ambientSources;
    [Tooltip("Bang huong dan nguoi moi: xong thi tu phat thuyet minh. De trong = chi phat khi bam nut trong menu.")]
    [SerializeField] private TutorialPanel tutorial;

    // Frame vua bam Play: file nen (Streaming) co the chua bao isPlaying ngay, dung tuong nham la da het
    private int startFrame;
    private bool hasAutoPlayed;

    public event Action<bool> PlayingChanged;

    public bool IsPlaying { get; private set; }

    void Awake()
    {
        if (narrationSource == null || narrationSource.clip == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(NarrationPlayer)} on '{name}' needs Narration Source with a clip assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
        }
    }

    void OnEnable()
    {
        if (tutorial == null)
        {
            return;
        }

        tutorial.Completed += OnTutorialCompleted;
    }

    void OnDisable()
    {
        if (tutorial == null)
        {
            return;
        }

        tutorial.Completed -= OnTutorialCompleted;
    }

    void Update()
    {
        // App dang tam dung (bam nut Meta): nguon bi dung theo AudioListener, khong phai da nghe het
        if (!IsPlaying || AudioListener.pause || Time.frameCount <= startFrame || narrationSource.isPlaying)
        {
            return;
        }

        SetPlaying(false);
    }

    void OnDestroy()
    {
        // Thoat scene giua chung: tra tieng cho nguon moi truong (neu chung con song)
        SetAmbientMuted(false);
    }

    public void Toggle()
    {
        if (!enabled)
        {
            return;
        }

        // Khach da tu bat / tat truoc khi xong huong dan: ton trong lua chon do, khong tu phat nua
        hasAutoPlayed = true;
        SetPlaying(!IsPlaying);
    }

    // Ban xem tren may tinh (CastBindings): kinh chi bao bat / tat, file thuyet minh co san trong ban build nen may tinh tu phat
    public void SetPlayback(bool play)
    {
        if (!enabled || play == IsPlaying)
        {
            return;
        }

        SetPlaying(play);
    }

    private void OnTutorialCompleted()
    {
        if (!enabled || hasAutoPlayed)
        {
            return;
        }

        hasAutoPlayed = true;
        if (!IsPlaying)
        {
            SetPlaying(true);
        }
    }

    private void SetPlaying(bool play)
    {
        if (play)
        {
            narrationSource.Play();
            startFrame = Time.frameCount;
        }
        else
        {
            narrationSource.Stop();
        }

        SetAmbientMuted(play);
        IsPlaying = play;
        PlayingChanged?.Invoke(play);
    }

    private void SetAmbientMuted(bool muted)
    {
        if (ambientSources == null)
        {
            return;
        }

        foreach (AudioSource source in ambientSources)
        {
            if (source != null)
            {
                source.mute = muted;
            }
        }
    }
}
