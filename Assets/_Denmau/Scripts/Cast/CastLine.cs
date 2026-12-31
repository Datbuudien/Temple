using System.IO;
using UnityEngine;

// 1 tia cua tay cam (tia tro UI hoac duong cong teleport). Diem ghi theo toa do cua tay cam: may tinh noi suy tay toi dau tia dinh theo toi do
public class CastLine
{
    public const int MAX_POINTS = 12;
    public const int COLOR_SAMPLES = 5;

    // Tia cua XRI trong suot o goc va dam o giua: chi lay mau 2 dau thi tia se bien mat
    public static readonly float[] COLOR_TIMES = { 0f, 0.1f, 0.5f, 0.9f, 1f };

    public readonly Vector3[] Points = new Vector3[MAX_POINTS];
    public readonly Color32[] Colors = new Color32[COLOR_SAMPLES];

    public bool IsVisible;
    public int PointCount;
    public float StartWidth;
    public float EndWidth;

    public void Write(BinaryWriter writer)
    {
        writer.Write((byte)(IsVisible ? PointCount : 0));
        if (!IsVisible)
        {
            return;
        }

        for (int i = 0; i < PointCount; i++)
        {
            writer.Write(Mathf.FloatToHalf(Points[i].x));
            writer.Write(Mathf.FloatToHalf(Points[i].y));
            writer.Write(Mathf.FloatToHalf(Points[i].z));
        }

        writer.Write(Mathf.FloatToHalf(StartWidth));
        writer.Write(Mathf.FloatToHalf(EndWidth));
        foreach (Color32 color in Colors)
        {
            CastSnapshot.WriteColor(writer, color);
        }
    }

    public bool Read(BinaryReader reader)
    {
        PointCount = reader.ReadByte();
        IsVisible = PointCount > 0;
        if (PointCount > MAX_POINTS)
        {
            return false;
        }

        if (!IsVisible)
        {
            return true;
        }

        for (int i = 0; i < PointCount; i++)
        {
            Points[i] = new Vector3(ReadHalf(reader), ReadHalf(reader), ReadHalf(reader));
            if (!CastSnapshot.IsFinite(Points[i]))
            {
                return false;
            }
        }

        StartWidth = ReadHalf(reader);
        EndWidth = ReadHalf(reader);
        for (int i = 0; i < COLOR_SAMPLES; i++)
        {
            Colors[i] = CastSnapshot.ReadColor(reader);
        }

        return float.IsFinite(StartWidth) && float.IsFinite(EndWidth);
    }

    private static float ReadHalf(BinaryReader reader)
    {
        return Mathf.HalfToFloat(reader.ReadUInt16());
    }
}
