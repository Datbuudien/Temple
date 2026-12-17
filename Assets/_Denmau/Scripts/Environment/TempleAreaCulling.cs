using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Khuon vien va noi that den chinh la 2 model chi qua lai bang cong: dung khu nao thi tat han khu kia
// (khong ve, khong do bong, khong ton culling cho hang nghin renderer).
// Hai model chong len nhau ve toa do nen khong suy khu tu vi tri nguoi choi, ma theo cong vua di qua.
// Doi khu o afterStepLocomotion (truoc locomotionEnded) de StandingPadHider trong nhom vua bat kip nhan su kien teleport
public class TempleAreaCulling : MonoBehaviour
{
    [SerializeField] private TeleportationProvider teleportationProvider;
    [Tooltip("Cac cong dua vao den chinh.")]
    [SerializeField] private TemplePortalAnchor[] portalsIntoTemple;
    [Tooltip("Cac cong dua ra khuon vien.")]
    [SerializeField] private TemplePortalAnchor[] portalsToGrounds;
    [Tooltip("Chi bat khi dang o khuon vien: model DENMAU, be ngoai san, chim, la roi, co, den cot.")]
    [SerializeField] private GameObject[] groundsObjects;
    [Tooltip("Chi bat khi dang o trong den chinh: model noi that, be trong den, lua nen / nhang.")]
    [SerializeField] private GameObject[] templeObjects;
    [Tooltip("Bat neu diem xuat phat cua rig nam trong den chinh.")]
    [SerializeField] private bool startInTemple;

    private bool isInTemple;
    private bool hasPendingArea;
    private bool pendingInTemple;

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
    }

    void OnEnable()
    {
        if (!HasReferences())
        {
            return;
        }

        teleportationProvider.afterStepLocomotion += OnAfterTeleportStep;
        foreach (TemplePortalAnchor portal in portalsIntoTemple)
        {
            if (portal != null)
            {
                portal.teleporting.AddListener(OnTeleportingIntoTemple);
            }
        }

        foreach (TemplePortalAnchor portal in portalsToGrounds)
        {
            if (portal != null)
            {
                portal.teleporting.AddListener(OnTeleportingToGrounds);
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
        foreach (TemplePortalAnchor portal in portalsIntoTemple)
        {
            if (!ReferenceEquals(portal, null))
            {
                portal.teleporting.RemoveListener(OnTeleportingIntoTemple);
            }
        }

        foreach (TemplePortalAnchor portal in portalsToGrounds)
        {
            if (!ReferenceEquals(portal, null))
            {
                portal.teleporting.RemoveListener(OnTeleportingToGrounds);
            }
        }

        hasPendingArea = false;
    }

    private void OnTeleportingIntoTemple(TeleportingEventArgs args)
    {
        pendingInTemple = true;
        hasPendingArea = true;
    }

    private void OnTeleportingToGrounds(TeleportingEventArgs args)
    {
        pendingInTemple = false;
        hasPendingArea = true;
    }

    // Yeu cau teleport chi duoc xep hang luc tha nut, rig doi cho o buoc ap dung sau do: doi khu dung luc nay de khong thay khu moi bien mat 1 frame
    private void OnAfterTeleportStep(LocomotionProvider provider)
    {
        if (!hasPendingArea)
        {
            return;
        }

        hasPendingArea = false;
        isInTemple = pendingInTemple;
        ApplyArea(isInTemple);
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
