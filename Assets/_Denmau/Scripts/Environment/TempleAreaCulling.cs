using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Khuon vien va noi that den chinh la 2 model chi qua lai bang bien cong (bam chon): dung khu nao thi tat han khu kia
// (khong ve, khong do bong, khong ton culling cho hang nghin renderer).
// Hai model chong len nhau ve toa do nen khong suy khu tu vi tri nguoi choi, ma theo cong vua di qua.
// Doi khu o afterStepLocomotion (truoc locomotionEnded) de StandingPadHider trong nhom vua bat kip nhan su kien teleport
public class TempleAreaCulling : MonoBehaviour
{
    // Gia tri cua CurrentTemple, cung cach goi voi Den Van Phuong (co 2 den) de Scripts/Cast dung chung 1 code
    public const int GROUNDS = -1;
    private const int MAIN_TEMPLE = 0;

    [SerializeField] private TeleportationProvider teleportationProvider;
    [Tooltip("Cac bien dua vao den chinh.")]
    [SerializeField] private TemplePortalSign[] portalsIntoTemple;
    [Tooltip("Cac bien dua ra khuon vien.")]
    [SerializeField] private TemplePortalSign[] portalsToGrounds;
    [Tooltip("Chi bat khi dang o khuon vien: model DENMAU, be ngoai san, chim, la roi, co, den cot.")]
    [SerializeField] private GameObject[] groundsObjects;
    [Tooltip("Chi bat khi dang o trong den chinh: model noi that, be trong den, lua nen / nhang.")]
    [SerializeField] private GameObject[] templeObjects;
    [Tooltip("Bat neu diem xuat phat cua rig nam trong den chinh.")]
    [SerializeField] private bool startInTemple;
    [Tooltip("Tam den truoc mat (ScreenFader con cua camera). De trong thi qua cong la doi khu ngay, khong mo den.")]
    [SerializeField] private ScreenFader screenFader;
    [Tooltip("Thoi gian toi dan truoc khi dich chuyen qua cong (giay). Teleport giua cac pad khong bi cham lai.")]
    [Min(0f)]
    [SerializeField] private float fadeOutDuration = 0.25f;
    [Tooltip("Giu den them sau khi doi khu: che frame bi khung luc bat ca model (giay).")]
    [Min(0f)]
    [SerializeField] private float blackHoldDuration = 0.1f;
    [Tooltip("Thoi gian sang lai o khu moi (giay).")]
    [Min(0f)]
    [SerializeField] private float fadeInDuration = 0.35f;

    private bool isInTemple;
    private bool hasPendingArea;
    private bool pendingInTemple;
    // Do tre teleport goc cua provider (pad): chi keo dai luc di qua cong, xong tra lai
    private float defaultDelayTime;
    private bool isFading;

    // Khu dang dung (minimap chon ban do theo day): 2 model chong toa do nen khong suy duoc tu vi tri
    public bool IsInTemple => isInTemple;
    public int CurrentTemple => isInTemple ? MAIN_TEMPLE : GROUNDS;

    void Awake()
    {
        if (!HasReferences())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(TempleAreaCulling)} on '{name}' needs Teleportation Provider, Portals Into Temple, Portals To Grounds, Grounds Objects and Temple Objects assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        isInTemple = startInTemple;
        defaultDelayTime = teleportationProvider.delayTime;
    }

    void OnEnable()
    {
        if (!HasReferences())
        {
            return;
        }

        teleportationProvider.afterStepLocomotion += OnAfterTeleportStep;
        foreach (TemplePortalSign portal in portalsIntoTemple)
        {
            if (portal != null)
            {
                portal.Used += OnUsedIntoTemple;
            }
        }

        foreach (TemplePortalSign portal in portalsToGrounds)
        {
            if (portal != null)
            {
                portal.Used += OnUsedToGrounds;
            }
        }

        hasPendingArea = false;
        ApplyArea(isInTemple);
    }

    // Khong bat lai khu dang tat: luc thoat scene cac object co the dang bi huy, SetActive se loi
    void OnDisable()
    {
        if (!HasReferences())
        {
            return;
        }

        teleportationProvider.afterStepLocomotion -= OnAfterTeleportStep;
        foreach (TemplePortalSign portal in portalsIntoTemple)
        {
            if (!ReferenceEquals(portal, null))
            {
                portal.Used -= OnUsedIntoTemple;
            }
        }

        foreach (TemplePortalSign portal in portalsToGrounds)
        {
            if (!ReferenceEquals(portal, null))
            {
                portal.Used -= OnUsedToGrounds;
            }
        }

        hasPendingArea = false;
        StopPortalFade();
    }

    // Ban xem tren may tinh (CastBindings): theo khu cua kinh, khong qua cong nen khong mo den o day
    public void ShowArea(int temple)
    {
        if (!enabled || temple == CurrentTemple || temple < GROUNDS || temple > MAIN_TEMPLE)
        {
            return;
        }

        hasPendingArea = false;
        isInTemple = temple == MAIN_TEMPLE;
        ApplyArea(isInTemple);
    }

    private void OnUsedIntoTemple()
    {
        pendingInTemple = true;
        hasPendingArea = true;
        StartPortalFade();
    }

    private void OnUsedToGrounds()
    {
        pendingInTemple = false;
        hasPendingArea = true;
        StartPortalFade();
    }

    // Yeu cau teleport chi duoc xep hang luc bam bien, rig doi cho o buoc ap dung sau do: doi khu dung luc nay de khong thay khu moi bien mat 1 frame
    private void OnAfterTeleportStep(LocomotionProvider provider)
    {
        if (!hasPendingArea)
        {
            return;
        }

        hasPendingArea = false;
        isInTemple = pendingInTemple;
        ApplyArea(isInTemple);
        FinishPortalFade();
    }

    // Bien goi su kien nay ngay truoc khi xep yeu cau, truoc khi provider xu ly no -> dat do tre o day kip ap dung cho chinh lan teleport nay
    private void StartPortalFade()
    {
        if (screenFader == null)
        {
            return;
        }

        teleportationProvider.delayTime = fadeOutDuration;
        screenFader.FadeOut(fadeOutDuration);
        isFading = true;
    }

    // Khu moi vua bat trong luc man hinh con den: giu den them chut roi moi sang
    private void FinishPortalFade()
    {
        if (!isFading)
        {
            return;
        }

        isFading = false;
        teleportationProvider.delayTime = defaultDelayTime;
        if (screenFader != null)
        {
            screenFader.FadeIn(fadeInDuration, blackHoldDuration);
        }
    }

    // Tat giua chung (thoat scene, tat component): tra do tre cho pad va bo man den, khong de ket toi
    private void StopPortalFade()
    {
        if (!isFading)
        {
            return;
        }

        isFading = false;
        teleportationProvider.delayTime = defaultDelayTime;
        if (screenFader != null)
        {
            screenFader.Clear();
        }
    }

    private void ApplyArea(bool inTemple)
    {
        SetObjectsActive(templeObjects, inTemple);
        SetObjectsActive(groundsObjects, !inTemple);
    }

    private static void SetObjectsActive(GameObject[] objects, bool active)
    {
        foreach (GameObject item in objects)
        {
            if (item != null && item.activeSelf != active)
            {
                item.SetActive(active);
            }
        }
    }

    private bool HasReferences()
    {
        return teleportationProvider != null
            && portalsIntoTemple != null && portalsIntoTemple.Length > 0
            && portalsToGrounds != null && portalsToGrounds.Length > 0
            && groundsObjects != null && groundsObjects.Length > 0
            && templeObjects != null && templeObjects.Length > 0;
    }
}
