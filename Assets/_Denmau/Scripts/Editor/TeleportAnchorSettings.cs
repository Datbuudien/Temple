using System;
using System.Collections.Generic;
using UnityEngine;

// Tham so rai teleport pad cho 1 khu. San rong va trong den chat can khoang cach khac nhau
[Serializable]
public class TeleportAnchorSettings
{
    public GameObject mapRoot;
    [Tooltip("Ten nhom con trong TeleportPoints. Sinh lai chi thay nhom nay.")]
    public string groupName = "Pads";
    [Tooltip("Diem xuat phat: chi giu pad di noi tiep duoc tu day.")]
    public Vector3 startPoint;
    [Tooltip("Tam teleport thoai mai (m). Luoi cach = 75% gia tri nay.")]
    [Min(1f)] public float maxTeleportDistance = 8f;
    [Tooltip("Cho dung lech cao hon diem xuat phat qua muc nay (ban tho, mai nha) bi bo.")]
    public float maxStandHeight = 0.35f;
    [Tooltip("Mat doc hon goc nay khong dat pad.")]
    [Range(0f, 45f)] public float maxSlopeAngle = 20f;
    public float playerRadius = 0.35f;
    public float playerHeight = 1.8f;
    [Tooltip("Chi dat pad o cho co mai che (trong nha).")]
    public bool requireRoof;
    [Tooltip("Khong dat pad gan cac diem nay (cho dat cong dich chuyen).")]
    public List<Vector3> keepClear = new List<Vector3>();
    public float keepClearRadius = 1.2f;
}
