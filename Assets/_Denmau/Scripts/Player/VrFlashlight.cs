using UnityEngine;

// Den pin tren tay cam trai, giong Test_3D: tu bat khi troi toi, bop co tay trai (hoac phim L khi thu tren may tinh) de bat / tat.
// Co thay cho nut X cua Test_3D: nguoi moi de tim hon (nguoi dung yeu cau, 18/12/2026)
// Component nam ngoai Left Controller vi object tay cam bi tat khi mat tin hieu
public class VrFlashlight : MonoBehaviour
{
    [SerializeField] private InputReader inputReader;
    [SerializeField] private TimeOfDayController timeOfDay;
    [Tooltip("Spot Light cua den pin, TAT san.")]
    [SerializeField] private Light beam;
    [Tooltip("Luong sang nhin thay duoc + mat kinh den, TAT san.")]
    [SerializeField] private Renderer beamGlow;
    [Tooltip("Dau den pin duoi Left Controller.")]
    [SerializeField] private Transform handAnchor;
    [Tooltip("Cho gan den khi tay cam trai khong hoat dong (Play khong deo kinh, tay cam ngu), duoi Main Camera.")]
    [SerializeField] private Transform headAnchor;
    [Tooltip("Tick = troi toi thi den pin tu bat, troi sang thi tu tat.")]
    [SerializeField] private bool turnOnAtNight = true;
    [Tooltip("Tick = chieu vat o gan thi den tu giam sang, tuong trang trong den do bi choi trang. Bo tick = sang co dinh nhu Test_3D.")]
    [SerializeField] private bool dimWhenClose;
    [Tooltip("Do sang muon co tren be mat dang chieu, chi dung khi tick Dim When Close.")]
    [Min(0.1f)]
    [SerializeField] private float surfaceBrightness = 2f;

    private bool isReady;
    private float fullIntensity;

    public bool IsOn => beam != null && beam.enabled;

    void Awake()
    {
        if (inputReader == null || timeOfDay == null || beam == null || beamGlow == null || handAnchor == null || headAnchor == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(VrFlashlight)} on '{name}' needs InputReader, Time Of Day, Beam, Beam Glow, Hand Anchor and Head Anchor assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        fullIntensity = beam.intensity;
        isReady = true;
    }

    void OnEnable()
    {
        if (!isReady)
        {
            return;
        }

        inputReader.FlashlightTogglePressed += OnFlashlightTogglePressed;
        timeOfDay.TimeOfDayChanged += OnTimeOfDayChanged;
        // Controller co the da dat buoi dau truoc khi component nay bat -> doc lai thay vi doi su kien
        SetOn(turnOnAtNight && timeOfDay.Current == TimeOfDay.Evening);
    }

    void OnDisable()
    {
        if (!isReady)
        {
            return;
        }

        inputReader.FlashlightTogglePressed -= OnFlashlightTogglePressed;
        timeOfDay.TimeOfDayChanged -= OnTimeOfDayChanged;
        SetOn(false);
    }

    // Tay cam co the mat / co lai tin hieu bat cu luc nao trong khi den dang bat
    void Update()
    {
        if (beam.enabled)
        {
            RefreshAnchor();
            beam.intensity = GetIntensity();
        }
    }

    // Public cho ban xem tren may tinh (CastBindings): den bat / tat theo kinh
    public void SetOn(bool isOn)
    {
        // Beam da duoc dat lai cha sang tay cam -> luc thoat Play / doi scene no co the bi huy truoc OnDisable cua component nay
        if (beam == null || beamGlow == null)
        {
            return;
        }

        if (isOn)
        {
            RefreshAnchor();
            beam.intensity = GetIntensity();
        }

        beam.enabled = isOn;
        beamGlow.enabled = isOn;
    }

    private void OnFlashlightTogglePressed()
    {
        SetOn(!beam.enabled);
    }

    private void OnTimeOfDayChanged(TimeOfDay newTimeOfDay)
    {
        if (turnOnAtNight)
        {
            SetOn(newTimeOfDay == TimeOfDay.Evening);
        }
    }

    // Anh sang giam theo binh phuong khoang cach -> nhan nguoc lai de be mat gan khong bi chay sang
    private float GetIntensity()
    {
        Transform source = beam.transform;
        if (!dimWhenClose || !Physics.Raycast(source.position, source.forward, out RaycastHit hit, beam.range,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return fullIntensity;
        }

        return Mathf.Min(surfaceBrightness * hit.distance * hit.distance, fullIntensity);
    }

    private void RefreshAnchor()
    {
        Transform anchor = handAnchor.gameObject.activeInHierarchy ? handAnchor : headAnchor;
        if (beam.transform.parent != anchor)
        {
            beam.transform.SetParent(anchor, false);
        }
    }
}
