using System.IO;

// Dinh dang goi UDP giua kinh va may tinh. Kinh hoi bang broadcast, may tinh tra loi thang ve kinh -> khong ai phai go IP
public static class CastProtocol
{
    // Moi den 1 cong rieng (Van Phuong 47810, Den Mau 47811): 2 app chay chung mang khong lay nham hinh cua nhau
    public const int VIEWER_PORT = 47811;
    // Doi cach ghi goi thi tang so nay: 2 ban build lech nhau se bao ro thay vi hien hinh sai
    public const byte VERSION = 2;

    private const uint MAGIC = 0x54534344;

    public static void WriteHeader(BinaryWriter writer, CastPacketType type, int layoutId, uint sessionId)
    {
        writer.Write(MAGIC);
        writer.Write(VERSION);
        writer.Write((byte)type);
        writer.Write(layoutId);
        writer.Write(sessionId);
    }

    // Goi la cua chuong trinh khac tren cung cong -> false. Goi bi cat cut se nem EndOfStreamException, noi goi bat lay
    public static bool TryReadHeader(BinaryReader reader, out byte version, out CastPacketType type, out int layoutId, out uint sessionId)
    {
        version = 0;
        type = 0;
        layoutId = 0;
        sessionId = 0;
        if (reader.ReadUInt32() != MAGIC)
        {
            return false;
        }

        version = reader.ReadByte();
        type = (CastPacketType)reader.ReadByte();
        layoutId = reader.ReadInt32();
        sessionId = reader.ReadUInt32();
        return true;
    }
}
