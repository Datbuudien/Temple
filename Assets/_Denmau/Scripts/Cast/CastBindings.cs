using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Danh sach moi thu trong scene can giong nhau giua kinh va may tinh. Kinh goi Capture de chup, may tinh goi Apply de dat lai.
// Khong bam tay vao Inspector: menu Setup Cast dien het. Thu tu trong danh sach la "ten" cua tung thu trong goi UDP,
// nen APK va EXE phai build tu cung 1 scene (LayoutId kiem tra)
public class CastBindings : MonoBehaviour
{
    private const int LINE_BUFFER_SIZE = 256;
    // Nhay xa hon muc nay giua 2 goi (m) = teleport: noi suy se thay canh vut qua mat
    private const float JUMP_DISTANCE = 0.3f;
    // Doc gradient cua LineRenderer tao rac: mau tia doi cham, khong can doc moi khung hinh
    private const float LINE_COLOR_INTERVAL = 0.06f;

    [Tooltip("Dau van tay cua danh sach ben duoi, menu Setup Cast tinh.")]
    [SerializeField] private int layoutId;
    [Tooltip("Rig dung dau, cha dung truoc con: rig, camera, tay cam, cac bang UI.")]
    [SerializeField] private Transform[] poses;
    [Tooltip("Object bat / tat theo kinh: bang UI, minimap, tay cam, tia.")]
    [SerializeField] private GameObject[] activeObjects;
    [SerializeField] private CanvasGroup[] groups;
    [Tooltip("Thanh tien do keo bang anchorMax.x.")]
    [SerializeField] private RectTransform[] fills;
    [Tooltip("Nen cua cac nut: mau dang hien (tro vao, dang bam, dang chon).")]
    [SerializeField] private Graphic[] buttonGraphics;
    [SerializeField] private LineRenderer[] lines;
    [Tooltip("Tay cam giu tia cung thu tu voi Lines.")]
    [SerializeField] private Transform[] lineOwners;
    [Tooltip("Cac dong chu doi luc chay.")]
    [SerializeField] private TMP_Text[] texts;

    [Header("Trang thai")]
    [SerializeField] private TempleAreaCulling areaCulling;
    [SerializeField] private TimeOfDayController timeOfDay;
    [SerializeField] private VrFlashlight flashlight;
    [SerializeField] private ScreenFader screenFader;
    [SerializeField] private TeleportPadVisibility padVisibility;
    [SerializeField] private TeleportPadHighlight[] pads;
    [SerializeField] private StandingPadHider[] standingPadHiders;
    [Tooltip("De trong neu scene chua co thuyet minh.")]
    [SerializeField] private NarrationPlayer narration;

    private Vector3[] lineBuffer;
    private Gradient lineGradient;
    private GradientColorKey[] lineColorKeys;
    private GradientAlphaKey[] lineAlphaKeys;
    private string[] sentTexts;
    private int nextText;
    private float nextLineColorTime;
    private int shownPad = CastSnapshot.NO_PAD;
    private bool wasNarrationOn;
    private bool isValid;

    public int LayoutId => layoutId;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(CastBindings)} on '{name}' is not set up (run Tools > DenMau > Setup Cast). Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        lineBuffer = new Vector3[LINE_BUFFER_SIZE];
        lineGradient = new Gradient();
        lineColorKeys = new GradientColorKey[CastLine.COLOR_SAMPLES];
        lineAlphaKeys = new GradientAlphaKey[CastLine.COLOR_SAMPLES];
        sentTexts = new string[texts.Length];
        isValid = true;
    }

    public CastSnapshot CreateSnapshot()
    {
        return new CastSnapshot(poses.Length, activeObjects.Length, groups.Length, fills.Length, buttonGraphics.Length, lines.Length);
    }

    public void Capture(CastSnapshot snapshot)
    {
        if (!isValid)
        {
            return;
        }

        snapshot.Area = areaCulling.CurrentTemple;
        snapshot.TimeOfDay = timeOfDay.Current;
        snapshot.IsFlashlightOn = flashlight.IsOn;
        snapshot.IsNarrationOn = narration != null && narration.IsPlaying;
        snapshot.IsAudioPaused = AudioListener.pause;
        snapshot.FadeAlpha = screenFader.Alpha;
        snapshot.ArePadsVisible = padVisibility.ArePadsVisible;
        snapshot.HoveredPad = snapshot.ArePadsVisible ? FindHoveredPad() : CastSnapshot.NO_PAD;

        for (int i = 0; i < poses.Length; i++)
        {
            snapshot.Poses[i] = poses[i] != null ? new Pose(poses[i].position, poses[i].rotation) : Pose.identity;
        }

        for (int i = 0; i < activeObjects.Length; i++)
        {
            snapshot.ActiveFlags[i] = activeObjects[i] != null && activeObjects[i].activeSelf;
        }

        for (int i = 0; i < groups.Length; i++)
        {
            snapshot.GroupAlphas[i] = groups[i] != null ? groups[i].alpha : 0f;
        }

        for (int i = 0; i < fills.Length; i++)
        {
            snapshot.Fills[i] = fills[i] != null ? fills[i].anchorMax.x : 0f;
        }

        for (int i = 0; i < buttonGraphics.Length; i++)
        {
            snapshot.GraphicColors[i] = buttonGraphics[i] != null ? buttonGraphics[i].canvasRenderer.GetColor() : Color.white;
        }

        CaptureLines(snapshot);
        CaptureText(snapshot);
    }

    // from = goi dang hien, to = goi ke tiep. Tu the thi noi suy, con lai lay nguyen cua from
    public void Apply(CastSnapshot from, CastSnapshot to, float blend, bool isFirst)
    {
        if (!isValid)
        {
            return;
        }

        bool changedArea = from.Area != areaCulling.CurrentTemple;
        areaCulling.ShowArea(from.Area);
        ApplyTimeOfDay(from.TimeOfDay, isFirst);
        for (int i = 0; i < activeObjects.Length; i++)
        {
            if (activeObjects[i] != null && activeObjects[i].activeSelf != from.ActiveFlags[i])
            {
                activeObjects[i].SetActive(from.ActiveFlags[i]);
            }
        }

        Vector3 oldRigPosition = poses[0].position;
        for (int i = 0; i < poses.Length; i++)
        {
            if (poses[i] != null)
            {
                Pose pose = Interpolate(from.Poses[i], to.Poses[i], blend);
                poses[i].SetPositionAndRotation(pose.position, pose.rotation);
            }
        }

        // Doi buoi co the tu bat den pin -> dat lai theo kinh sau cung
        if (flashlight.IsOn != from.IsFlashlightOn)
        {
            flashlight.SetOn(from.IsFlashlightOn);
        }

        screenFader.Show(Mathf.Clamp01(from.FadeAlpha));
        ApplyPads(from, isFirst || changedArea || IsJump(oldRigPosition, poses[0].position));
        ApplyNarration(from.IsNarrationOn, isFirst);
        ApplyUi(from);
        for (int i = 0; i < lines.Length; i++)
        {
            ApplyLine(lines[i], lineOwners[i], from.Lines[i]);
        }
    }

    public void ApplyText(int index, string value)
    {
        if (!isValid || index < 0 || index >= texts.Length || texts[index] == null || texts[index].text == value)
        {
            return;
        }

        texts[index].text = value;
    }

    // Truoc khi co goi dau tien: chi thay canh den, khong co tay cam hay bang nao lo lung
    public void HideAll()
    {
        if (!isValid)
        {
            return;
        }

        foreach (GameObject item in activeObjects)
        {
            if (item != null)
            {
                item.SetActive(false);
            }
        }
    }

    private static Pose Interpolate(Pose from, Pose to, float blend)
    {
        if (IsJump(from.position, to.position))
        {
            return from;
        }

        return new Pose(Vector3.Lerp(from.position, to.position, blend), Quaternion.Slerp(from.rotation, to.rotation, blend));
    }

    private static bool IsJump(Vector3 from, Vector3 to)
    {
        return (from - to).sqrMagnitude > JUMP_DISTANCE * JUMP_DISTANCE;
    }

    private void ApplyTimeOfDay(TimeOfDay target, bool isFirst)
    {
        if (target == timeOfDay.Current)
        {
            return;
        }

        // Moi ket noi thi vao dung buoi ngay; dang xem thi chuyen dan nhu tren kinh
        if (isFirst)
        {
            timeOfDay.Apply(target);
            return;
        }

        timeOfDay.TransitionTo(target);
    }

    // Chi lam khi kinh vua doi: may tinh nghe het som hon kinh 1 chut ma so voi trang thai hien tai thi se phat lai tu dau
    private void ApplyNarration(bool isOn, bool isFirst)
    {
        if (narration == null || (!isFirst && isOn == wasNarrationOn))
        {
            return;
        }

        wasNarrationOn = isOn;
        narration.SetPlayback(isOn);
    }

    private void ApplyPads(CastSnapshot snapshot, bool hasMoved)
    {
        if (padVisibility.ArePadsVisible != snapshot.ArePadsVisible)
        {
            padVisibility.SetPadsVisible(snapshot.ArePadsVisible);
        }

        if (snapshot.HoveredPad != shownPad)
        {
            SetPadHovered(shownPad, false);
            SetPadHovered(snapshot.HoveredPad, true);
            shownPad = snapshot.HoveredPad;
        }

        if (!hasMoved)
        {
            return;
        }

        foreach (StandingPadHider hider in standingPadHiders)
        {
            if (hider != null && hider.isActiveAndEnabled)
            {
                hider.Refresh();
            }
        }
    }

    private void SetPadHovered(int index, bool hovered)
    {
        if (index >= 0 && index < pads.Length && pads[index] != null)
        {
            pads[index].SetHovered(hovered);
        }
    }

    private void ApplyUi(CastSnapshot snapshot)
    {
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i] != null)
            {
                groups[i].alpha = snapshot.GroupAlphas[i];
            }
        }

        for (int i = 0; i < fills.Length; i++)
        {
            if (fills[i] != null && !Mathf.Approximately(fills[i].anchorMax.x, snapshot.Fills[i]))
            {
                fills[i].anchorMax = new Vector2(snapshot.Fills[i], fills[i].anchorMax.y);
            }
        }

        for (int i = 0; i < buttonGraphics.Length; i++)
        {
            if (buttonGraphics[i] != null)
            {
                buttonGraphics[i].canvasRenderer.SetColor(snapshot.GraphicColors[i]);
            }
        }
    }

    private int FindHoveredPad()
    {
        for (int i = 0; i < pads.Length; i++)
        {
            if (pads[i] != null && pads[i].IsHovered)
            {
                return i;
            }
        }

        return CastSnapshot.NO_PAD;
    }

    private void CaptureLines(CastSnapshot snapshot)
    {
        bool readColors = Time.unscaledTime >= nextLineColorTime;
        if (readColors)
        {
            nextLineColorTime = Time.unscaledTime + LINE_COLOR_INTERVAL;
        }

        for (int i = 0; i < lines.Length; i++)
        {
            CaptureLine(lines[i], lineOwners[i], snapshot.Lines[i], readColors);
        }
    }

    private void CaptureLine(LineRenderer source, Transform owner, CastLine line, bool readColors)
    {
        bool wasVisible = line.IsVisible;
        line.IsVisible = source != null && owner != null && source.enabled && source.gameObject.activeInHierarchy && source.positionCount > 1;
        if (!line.IsVisible)
        {
            return;
        }

        int sourceCount = source.GetPositions(lineBuffer);
        line.PointCount = Mathf.Min(sourceCount, CastLine.MAX_POINTS);
        for (int i = 0; i < line.PointCount; i++)
        {
            // Duong cong co nhieu diem hon: lay deu, luon giu diem dau va diem cuoi
            Vector3 point = lineBuffer[i * (sourceCount - 1) / (line.PointCount - 1)];
            line.Points[i] = owner.InverseTransformPoint(source.useWorldSpace ? point : source.transform.TransformPoint(point));
        }

        line.StartWidth = source.startWidth;
        line.EndWidth = source.endWidth;
        if (!readColors && wasVisible)
        {
            return;
        }

        Gradient gradient = source.colorGradient;
        for (int i = 0; i < CastLine.COLOR_SAMPLES; i++)
        {
            line.Colors[i] = gradient.Evaluate(CastLine.COLOR_TIMES[i]);
        }
    }

    private void ApplyLine(LineRenderer target, Transform owner, CastLine line)
    {
        if (target == null || owner == null)
        {
            return;
        }

        target.enabled = line.IsVisible;
        if (!line.IsVisible)
        {
            return;
        }

        for (int i = 0; i < line.PointCount; i++)
        {
            lineBuffer[i] = owner.TransformPoint(line.Points[i]);
        }

        for (int i = 0; i < CastLine.COLOR_SAMPLES; i++)
        {
            Color color = line.Colors[i];
            lineColorKeys[i] = new GradientColorKey(color, CastLine.COLOR_TIMES[i]);
            lineAlphaKeys[i] = new GradientAlphaKey(color.a, CastLine.COLOR_TIMES[i]);
        }

        lineGradient.SetKeys(lineColorKeys, lineAlphaKeys);
        target.useWorldSpace = true;
        target.positionCount = line.PointCount;
        target.SetPositions(lineBuffer);
        target.startWidth = line.StartWidth;
        target.endWidth = line.EndWidth;
        target.colorGradient = lineGradient;
    }

    // Dong vua doi di truoc de bang moi hien ra da dung chu; khong co gi doi thi xoay vong, bu cho goi bi rot
    private void CaptureText(CastSnapshot snapshot)
    {
        if (texts.Length == 0)
        {
            return;
        }

        int index = FindChangedText();
        if (index == CastSnapshot.NO_TEXT)
        {
            index = nextText;
            nextText = (nextText + 1) % texts.Length;
        }

        sentTexts[index] = GetText(index);
        snapshot.TextIndex = index;
        snapshot.Text = sentTexts[index];
    }

    private int FindChangedText()
    {
        for (int i = 0; i < texts.Length; i++)
        {
            if (sentTexts[i] != GetText(i))
            {
                return i;
            }
        }

        return CastSnapshot.NO_TEXT;
    }

    private string GetText(int index)
    {
        return texts[index] != null && texts[index].text != null ? texts[index].text : string.Empty;
    }

    private bool HasReferences()
    {
        return poses != null && poses.Length > 0 && poses[0] != null && activeObjects != null && groups != null && fills != null
            && buttonGraphics != null && lines != null && lineOwners != null && lines.Length == lineOwners.Length && texts != null
            && areaCulling != null && timeOfDay != null && flashlight != null && screenFader != null && padVisibility != null
            && pads != null && standingPadHiders != null;
    }
}
