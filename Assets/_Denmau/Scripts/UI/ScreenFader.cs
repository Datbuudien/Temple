using UnityEngine;

// Mo den / sang lai tam nhin bang qua cau den boc quanh dau (shader DenMau/UI/Screen Fade).
// Mau dat qua MaterialPropertyBlock de khong sua file vat lieu, renderer tat han khi trong suot de khong ton GPU
public class ScreenFader : MonoBehaviour
{
    private static readonly int COLOR_ID = Shader.PropertyToID("_Color");
    private const float OPAQUE = 1f;
    private const float CLEAR = 0f;

    [Tooltip("Renderer qua cau den con cua camera (vat lieu M_ScreenFade).")]
    [SerializeField] private Renderer fadeRenderer;
    [SerializeField] private Color fadeColor = Color.black;

    private MaterialPropertyBlock propertyBlock;
    private float alpha;
    private float targetAlpha;
    private float fadeSpeed;
    private float holdRemaining;

    public float Alpha => alpha;

    void Awake()
    {
        if (fadeRenderer == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(ScreenFader)} on '{name}' needs Fade Renderer assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        propertyBlock = new MaterialPropertyBlock();
        SetAlpha(CLEAR);
    }

    void Update()
    {
        if (holdRemaining > 0f)
        {
            holdRemaining -= Time.deltaTime;
            return;
        }

        if (Mathf.Approximately(alpha, targetAlpha))
        {
            return;
        }

        SetAlpha(Mathf.MoveTowards(alpha, targetAlpha, fadeSpeed * Time.deltaTime));
    }

    public void FadeOut(float seconds)
    {
        StartFade(OPAQUE, seconds, 0f);
    }

    // Bat dau tu den han: lan mo den truoc co the chua kip toi 100% khi teleport xong
    public void FadeIn(float seconds, float holdSeconds)
    {
        if (propertyBlock == null)
        {
            return;
        }

        SetAlpha(OPAQUE);
        StartFade(CLEAR, seconds, holdSeconds);
    }

    // Ban xem tren may tinh (CastBindings): dat thang do den dang thay tren kinh, khong tu mo dan
    public void Show(float newAlpha)
    {
        if (propertyBlock == null || Mathf.Approximately(alpha, newAlpha))
        {
            return;
        }

        holdRemaining = 0f;
        targetAlpha = newAlpha;
        SetAlpha(newAlpha);
    }

    public void Clear()
    {
        // Luc thoat scene qua cau co the da bi huy truoc
        if (propertyBlock == null || fadeRenderer == null)
        {
            return;
        }

        holdRemaining = 0f;
        targetAlpha = CLEAR;
        SetAlpha(CLEAR);
    }

    private void StartFade(float target, float seconds, float holdSeconds)
    {
        if (propertyBlock == null)
        {
            return;
        }

        targetAlpha = target;
        holdRemaining = holdSeconds;
        // 0 giay = doi ngay o frame sau
        fadeSpeed = seconds > 0f ? 1f / seconds : float.MaxValue;
    }

    private void SetAlpha(float value)
    {
        alpha = value;
        fadeRenderer.enabled = alpha > 0f;
        Color color = fadeColor;
        color.a = alpha;
        propertyBlock.SetColor(COLOR_ID, color);
        fadeRenderer.SetPropertyBlock(propertyBlock);
    }
}
