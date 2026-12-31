using UnityEngine;

// Bam nut Meta (hoac thao kinh) thi app mat focus: Meta yeu cau app tam dung. Dung thoi gian (bang troi theo dau, chim, cay, chuyen buoi,
// thuyet minh...) va moi am thanh, co focus lai thi chay tiep dung cho cu.
// Khong khoa goc nhin: hinh do kinh tu dat theo dau, ep camera dung yen se lam ca canh dinh theo dau, gay chong mat
public class FocusPause : MonoBehaviour
{
    private const float PAUSED_TIME_SCALE = 0f;

    [Tooltip("Tam dung ca khi chay trong Editor (click ra ngoai cua so Game cung tinh la mat focus, de tat cho de thu).")]
    [SerializeField] private bool pauseInEditor;

    private float resumeTimeScale = 1f;

    public bool IsPaused { get; private set; }

    void OnApplicationFocus(bool hasFocus)
    {
        if (Application.isEditor && !pauseInEditor)
        {
            return;
        }

        SetPaused(!hasFocus);
    }

    void OnDestroy()
    {
        // Doi scene / thoat luc dang dung: tra lai thoi gian va am thanh cho phan con lai
        SetPaused(false);
    }

    private void SetPaused(bool pause)
    {
        if (pause == IsPaused)
        {
            return;
        }

        IsPaused = pause;
        if (pause)
        {
            resumeTimeScale = Time.timeScale;
            Time.timeScale = PAUSED_TIME_SCALE;
        }
        else
        {
            Time.timeScale = resumeTimeScale;
        }

        AudioListener.pause = pause;
    }
}
