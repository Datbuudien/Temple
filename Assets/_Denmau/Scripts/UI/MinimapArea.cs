using System;
using UnityEngine;

// Ban do cua 1 khu: anh ve phang (duong di / cong trinh / cay) kem cham teleport va nhan ten (MinimapBuilder dung san).
// 1 don vi UI trong anh = 1 m
[Serializable]
public class MinimapArea
{
    [Tooltip("Anh ban do cua khu (con cua Map Pivot), chua san cac cham pad va nhan ten.")]
    [SerializeField] private RectTransform content;
    [Tooltip("Ten khu hien o goc ban do, chi bat khi dang o khu nay.")]
    [SerializeField] private GameObject title;
    [Tooltip("Nhan ten cac cho trong khu: luon giu thang dung khi ban do xoay.")]
    [SerializeField] private RectTransform[] labels;
    [Tooltip("Toa do the gioi (x, z) cua tam anh ban do.")]
    [SerializeField] private Vector2 worldCenter;
    [Tooltip("Nua chieu cao vung nhin thay tren minimap (m): nho thi phong to.")]
    [Min(1f)]
    [SerializeField] private float viewRadius = 30f;

    public RectTransform Content => content;
    public GameObject Title => title;
    public RectTransform[] Labels => labels;
    public Vector2 WorldCenter => worldCenter;
    public float ViewRadius => viewRadius;
}
