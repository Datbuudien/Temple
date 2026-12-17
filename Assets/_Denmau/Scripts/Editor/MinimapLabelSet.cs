using System;
using System.Collections.Generic;
using UnityEngine;

// Danh sach nhan ten tren minimap, chi Build Minimap doc (Editor). Sua chu / them dong trong file
// Data/Minimap/MinimapLabels.asset roi chay lai Tools > DenMau > Build Minimap.
// Nhan dat o tam cac vat co ten Object Name trong model (trung ten thi lay vat dau tien)
public class MinimapLabelSet : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Tooltip("Chu hien tren ban do (tieng Anh).")]
        [SerializeField] private string text;
        [Tooltip("Ten object trong model (Hierarchy) de dat nhan vao giua no.")]
        [SerializeField] private string objectName;
        [Tooltip("Bat: tim trong model noi that den chinh. Tat: tim trong khuon vien (DENMAU).")]
        [SerializeField] private bool inMainTemple;

        public Entry(string text, string objectName, bool inMainTemple)
        {
            this.text = text;
            this.objectName = objectName;
            this.inMainTemple = inMainTemple;
        }

        public string Text => text;
        public string ObjectName => objectName;
        public bool InMainTemple => inMainTemple;
    }

    [SerializeField] private List<Entry> entries = new List<Entry>();

    public IReadOnlyList<Entry> Entries => entries;

    public void SetEntries(List<Entry> values)
    {
        entries = values;
    }
}
