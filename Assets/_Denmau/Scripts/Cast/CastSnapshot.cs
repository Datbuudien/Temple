using System.IO;
using UnityEngine;

// Toan bo nhung gi may tinh can de ve lai 1 khung hinh cua kinh. Goi nao cung du trang thai (khong gui kieu "vua bam nut"):
// UDP rot 1 goi thi goi sau tu bu, 2 ben khong bao gio lech nhau
public class CastSnapshot
{
    public const int NO_PAD = -1;
    public const int NO_TEXT = -1;

    private const int BITS_PER_BYTE = 8;
    private const byte AUDIO_NARRATION_ON = 1;
    private const byte AUDIO_PAUSED = 2;
    private const float MIN_ROTATION_SQR = 0.5f;

    public readonly Pose[] Poses;
    public readonly bool[] ActiveFlags;
    public readonly float[] GroupAlphas;
    public readonly float[] Fills;
    public readonly Color32[] GraphicColors;
    public readonly CastLine[] Lines;

    public uint Sequence;
    // Dong ho cua kinh (giay)
    public double Time;
    public int Area;
    public TimeOfDay TimeOfDay;
    public bool IsFlashlightOn;
    public bool ArePadsVisible;
    // Am thanh khong di qua mang: may tinh co san file, chi can biet bat / tat va dang tam dung hay khong (chung 1 byte)
    public bool IsNarrationOn;
    public bool IsAudioPaused;
    public int HoveredPad = NO_PAD;
    public float FadeAlpha;
    // Moi goi chi mang 1 dong chu, xoay vong: gom het vao 1 goi thi vuot co goi Wi-Fi
    public int TextIndex = NO_TEXT;
    public string Text = string.Empty;

    public CastSnapshot(int poseCount, int flagCount, int groupCount, int fillCount, int graphicCount, int lineCount)
    {
        Poses = new Pose[poseCount];
        ActiveFlags = new bool[flagCount];
        GroupAlphas = new float[groupCount];
        Fills = new float[fillCount];
        GraphicColors = new Color32[graphicCount];
        Lines = new CastLine[lineCount];
        for (int i = 0; i < lineCount; i++)
        {
            Lines[i] = new CastLine();
        }
    }

    public void Write(BinaryWriter writer)
    {
        writer.Write(Sequence);
        writer.Write(Time);
        writer.Write((sbyte)Area);
        writer.Write((byte)TimeOfDay);
        writer.Write(IsFlashlightOn);
        writer.Write(ArePadsVisible);
        writer.Write((byte)((IsNarrationOn ? AUDIO_NARRATION_ON : 0) | (IsAudioPaused ? AUDIO_PAUSED : 0)));
        writer.Write((short)HoveredPad);
        writer.Write(FadeAlpha);
        foreach (Pose pose in Poses)
        {
            WritePose(writer, pose);
        }

        WriteFlags(writer);
        WriteFloats(writer, GroupAlphas);
        WriteFloats(writer, Fills);
        foreach (Color32 color in GraphicColors)
        {
            WriteColor(writer, color);
        }

        foreach (CastLine line in Lines)
        {
            line.Write(writer);
        }

        writer.Write((sbyte)TextIndex);
        writer.Write(Text);
    }

    // Du lieu tu mang: so hong (NaN) lot vao Transform se lam Unity bao loi lien tuc -> bo ca goi
    public bool Read(BinaryReader reader)
    {
        Sequence = reader.ReadUInt32();
        Time = reader.ReadDouble();
        Area = reader.ReadSByte();
        TimeOfDay = reader.ReadByte() == (byte)TimeOfDay.Evening ? TimeOfDay.Evening : TimeOfDay.Morning;
        IsFlashlightOn = reader.ReadBoolean();
        ArePadsVisible = reader.ReadBoolean();
        byte audio = reader.ReadByte();
        IsNarrationOn = (audio & AUDIO_NARRATION_ON) != 0;
        IsAudioPaused = (audio & AUDIO_PAUSED) != 0;
        HoveredPad = reader.ReadInt16();
        FadeAlpha = reader.ReadSingle();
        if (!double.IsFinite(Time) || !float.IsFinite(FadeAlpha))
        {
            return false;
        }

        for (int i = 0; i < Poses.Length; i++)
        {
            if (!TryReadPose(reader, out Poses[i]))
            {
                return false;
            }
        }

        ReadFlags(reader);
        if (!TryReadFloats(reader, GroupAlphas) || !TryReadFloats(reader, Fills))
        {
            return false;
        }

        for (int i = 0; i < GraphicColors.Length; i++)
        {
            GraphicColors[i] = ReadColor(reader);
        }

        foreach (CastLine line in Lines)
        {
            if (!line.Read(reader))
            {
                return false;
            }
        }

        TextIndex = reader.ReadSByte();
        Text = reader.ReadString();
        return true;
    }

    public static void WriteColor(BinaryWriter writer, Color32 color)
    {
        writer.Write(color.r);
        writer.Write(color.g);
        writer.Write(color.b);
        writer.Write(color.a);
    }

    public static Color32 ReadColor(BinaryReader reader)
    {
        return new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
    }

    public static bool IsFinite(Vector3 value)
    {
        return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }

    private static void WritePose(BinaryWriter writer, Pose pose)
    {
        writer.Write(pose.position.x);
        writer.Write(pose.position.y);
        writer.Write(pose.position.z);
        writer.Write(pose.rotation.x);
        writer.Write(pose.rotation.y);
        writer.Write(pose.rotation.z);
        writer.Write(pose.rotation.w);
    }

    private static bool TryReadPose(BinaryReader reader, out Pose pose)
    {
        Vector3 position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        Quaternion rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        pose = new Pose(position, rotation);
        float sqrLength = Quaternion.Dot(rotation, rotation);
        return IsFinite(position) && float.IsFinite(sqrLength) && sqrLength > MIN_ROTATION_SQR;
    }

    private static void WriteFloats(BinaryWriter writer, float[] values)
    {
        foreach (float value in values)
        {
            writer.Write(value);
        }
    }

    private static bool TryReadFloats(BinaryReader reader, float[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = reader.ReadSingle();
            if (!float.IsFinite(values[i]))
            {
                return false;
            }
        }

        return true;
    }

    private void WriteFlags(BinaryWriter writer)
    {
        for (int start = 0; start < ActiveFlags.Length; start += BITS_PER_BYTE)
        {
            int packed = 0;
            for (int bit = 0; bit < BITS_PER_BYTE && start + bit < ActiveFlags.Length; bit++)
            {
                packed |= ActiveFlags[start + bit] ? 1 << bit : 0;
            }

            writer.Write((byte)packed);
        }
    }

    private void ReadFlags(BinaryReader reader)
    {
        for (int start = 0; start < ActiveFlags.Length; start += BITS_PER_BYTE)
        {
            int packed = reader.ReadByte();
            for (int bit = 0; bit < BITS_PER_BYTE && start + bit < ActiveFlags.Length; bit++)
            {
                ActiveFlags[start + bit] = (packed & (1 << bit)) != 0;
            }
        }
    }
}
