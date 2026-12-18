using UnityEngine;

// Moi cay 1 nhip gio rieng: cay to lac cham va rong, bui nho lac nhanh va hep, cay canh nhau lech pha (shader Wind Foliage).
// So rieng di qua Renderer Shader User Value: khong phai nhan ban material, khong pha SRP Batcher.
// Unity khong luu gia tri nay trong scene nen phai dat lai luc vao scene; menu Vary Tree Sway tinh san tung so.
// Chi chay 1 lan trong Awake, khong ton Update
public class TreeSwayVariation : MonoBehaviour
{
    [Tooltip("Renderer cua cac cay (than, la, moi muc LOD). Menu Vary Tree Sway dien; thay model thi chay lai menu.")]
    [SerializeField] private MeshRenderer[] treeRenderers;
    [Tooltip("So goi cho renderer cung vi tri (pha, chieu cao, goc cay). Do menu tinh, dung sua tay.")]
    [SerializeField] private uint[] swayData;

    void Awake()
    {
        if (treeRenderers == null || swayData == null || treeRenderers.Length == 0 || treeRenderers.Length != swayData.Length)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(TreeSwayVariation)} on '{name}' needs Tree Renderers and Sway Data of the same length. Run Tools > DenMau > Vary Tree Sway. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        Apply();
    }

    public void Apply()
    {
        for (int i = 0; i < treeRenderers.Length; i++)
        {
            // Renderer bi xoa tay trong scene de lai o trong
            if (treeRenderers[i] != null)
            {
                treeRenderers[i].SetShaderUserValue(swayData[i]);
            }
        }
    }
}
