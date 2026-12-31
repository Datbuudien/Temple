public enum CastPacketType : byte
{
    // Kinh hoi trong mang: co may tinh nao dang cho khong
    Hello = 1,
    // May tinh tra loi: gui hinh ve day
    Viewer = 2,
    // Kinh gui trang thai cua ca khung hinh
    State = 3,
}
