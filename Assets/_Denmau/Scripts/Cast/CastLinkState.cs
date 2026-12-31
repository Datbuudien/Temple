public enum CastLinkState
{
    Waiting,
    Connected,
    // Da tung nhan duoc nhung kinh im lang (thao kinh, tat app, mat Wi-Fi)
    Lost,
    // APK va EXE build tu 2 ban scene khac nhau
    VersionMismatch,
    // Cong UDP dang bi chuong trinh khac giu (thuong la mo 2 cua so EXE)
    PortBusy,
}
