using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

// OpenXR "SRP Foveation" mac dinh muc 0 = tat: bat feature trong settings chua du, phai dat muc luc chay.
// XR display co the khoi dong sau scene nen thu lai moi frame toi khi dat duoc; quay lai app (thao kinh ra / deo lai) thi dat lai cho chac
public class FoveatedRenderingSetup : MonoBehaviour
{
    private const string NO_DISPLAY_WARNING = "No running XR display: foveated rendering was not turned on.";

    [Tooltip("0 = tat, 1 = manh nhat. Quest chia muc roi rac (0.5 ~ vua). Cang manh thi ria tam nhin cang mo, GPU cang nhe.")]
    [Range(0f, 1f)]
    [SerializeField] private float level = 0.5f;
    [Tooltip("Thu trong bao nhieu giay roi bo (vd. chay Editor khong co kinh).")]
    [Min(0f)]
    [SerializeField] private float retrySeconds = 10f;

    private readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
    private float retryEndTime;

    void Start()
    {
        retryEndTime = Time.unscaledTime + retrySeconds;
    }

    void Update()
    {
        if (TryApply())
        {
            enabled = false;
            return;
        }

        if (Time.unscaledTime < retryEndTime)
        {
            return;
        }

        Debug.LogWarning(NO_DISPLAY_WARNING, this);
        enabled = false;
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
        {
            return;
        }

        retryEndTime = Time.unscaledTime + retrySeconds;
        enabled = true;
    }

    private bool TryApply()
    {
        SubsystemManager.GetSubsystems(displays);
        foreach (XRDisplaySubsystem display in displays)
        {
            if (!display.running)
            {
                continue;
            }

            display.foveatedRenderingLevel = level;
            // Quest 3 khong co eye tracking: foveation co dinh o giua man hinh
            display.foveatedRenderingFlags = XRDisplaySubsystem.FoveatedRenderingFlags.None;
            return true;
        }

        return false;
    }
}
