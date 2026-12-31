using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

// Ben kinh: moi giay hoi trong mang co may tinh nao dang mo ban xem khong, co thi gui trang thai moi khung hinh.
// Khong co may tinh nao thi chi ton 1 goi nho moi giay. Mat mang khong anh huong gi toi nguoi dang deo kinh.
// Chay sau cung trong khung hinh: UI va tay cam da vao cho
[DefaultExecutionOrder(10000)]
public class CastSender : MonoBehaviour
{
    private const int RECEIVE_BUFFER_SIZE = 2048;
    private const int MAX_VIEWERS = 4;

    [SerializeField] private CastBindings bindings;
    [Tooltip("Bao lau thi hoi tim may tinh 1 lan (giay).")]
    [Min(0.1f)]
    [SerializeField] private float helloInterval = 1f;
    [Tooltip("May tinh im lang qua muc nay thi thoi gui cho no (giay).")]
    [Min(1f)]
    [SerializeField] private float viewerTimeout = 5f;

    private struct Viewer
    {
        public EndPoint endPoint;
        public float lastSeen;
    }

    private readonly List<Viewer> viewers = new List<Viewer>();
    private readonly List<EndPoint> helloTargets = new List<EndPoint>();
    private Socket socket;
    private MemoryStream sendStream;
    private BinaryWriter writer;
    private byte[] receiveBuffer;
    private MemoryStream receiveStream;
    private BinaryReader reader;
    private CastSnapshot snapshot;
    private uint sessionId;
    private uint sequence;
    private float nextHelloTime;

    void Awake()
    {
        if (bindings == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(CastSender)} on '{name}' needs Bindings assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        sendStream = new MemoryStream();
        writer = new BinaryWriter(sendStream);
        receiveBuffer = new byte[RECEIVE_BUFFER_SIZE];
        receiveStream = new MemoryStream(receiveBuffer);
        reader = new BinaryReader(receiveStream);
        snapshot = bindings.CreateSnapshot();
        // Moi lan mo app la 1 so khac: may tinh biet kinh vua khoi dong lai va dem goi tu dau
        sessionId = (uint)Guid.NewGuid().GetHashCode();
        helloTargets.Add(new IPEndPoint(IPAddress.Broadcast, CastProtocol.VIEWER_PORT));
        if (Application.isEditor)
        {
            // Thu Editor + EXE tren cung 1 may: broadcast co the di ra card mang khac
            helloTargets.Add(new IPEndPoint(IPAddress.Loopback, CastProtocol.VIEWER_PORT));
        }
    }

    void OnDisable()
    {
        CloseSocket();
    }

    void LateUpdate()
    {
        float now = Time.unscaledTime;
        if (now >= nextHelloTime)
        {
            nextHelloTime = now + helloInterval;
            SendHello();
        }

        ReceiveReplies(now);
        RemoveSilentViewers(now);
        if (viewers.Count > 0)
        {
            SendState();
        }
    }

    private void SendHello()
    {
        if (socket == null && !TryOpenSocket())
        {
            return;
        }

        BeginPacket(CastPacketType.Hello);
        foreach (EndPoint target in helloTargets)
        {
            if (!TrySend(target))
            {
                return;
            }
        }
    }

    private void SendState()
    {
        bindings.Capture(snapshot);
        snapshot.Sequence = ++sequence;
        snapshot.Time = Time.unscaledTimeAsDouble;
        BeginPacket(CastPacketType.State);
        snapshot.Write(writer);
        foreach (Viewer viewer in viewers)
        {
            if (!TrySend(viewer.endPoint))
            {
                return;
            }
        }
    }

    private void BeginPacket(CastPacketType type)
    {
        sendStream.SetLength(0);
        CastProtocol.WriteHeader(writer, type, bindings.LayoutId, sessionId);
    }

    private bool TryOpenSocket()
    {
        try
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { EnableBroadcast = true, Blocking = false };
            socket.Bind(new IPEndPoint(IPAddress.Any, 0));
            return true;
        }
        catch (SocketException)
        {
            CloseSocket();
            return false;
        }
    }

    // Mat Wi-Fi thi moi lan gui deu nem loi: dong lai, giay sau thu mo lai thay vi bat loi 72 lan moi giay
    private bool TrySend(EndPoint target)
    {
        try
        {
            socket.SendTo(sendStream.GetBuffer(), 0, (int)sendStream.Length, SocketFlags.None, target);
            return true;
        }
        catch (SocketException exception) when (exception.SocketErrorCode == SocketError.WouldBlock)
        {
            // Hang doi gui day: bo goi nay, goi sau co du trang thai
            return true;
        }
        catch (SocketException)
        {
            CloseSocket();
            return false;
        }
    }

    private void ReceiveReplies(float now)
    {
        try
        {
            while (socket != null && socket.Available > 0)
            {
                EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                // Keo dai MemoryStream la no xoa trang phan moi them: phai keo het co TRUOC khi nhan, sau khi nhan chi duoc thu ngan
                receiveStream.SetLength(RECEIVE_BUFFER_SIZE);
                int length = socket.ReceiveFrom(receiveBuffer, ref sender);
                receiveStream.SetLength(length);
                receiveStream.Position = 0;
                if (IsViewerReply())
                {
                    RefreshViewer(sender, now);
                }
            }
        }
        catch (SocketException)
        {
            // May tinh vua dong ban xem: Windows bao loi o lan doc ke tiep. Viewer het han se tu bi bo
        }
    }

    private bool IsViewerReply()
    {
        try
        {
            return CastProtocol.TryReadHeader(reader, out byte version, out CastPacketType type, out int layoutId, out uint session)
                && version == CastProtocol.VERSION && type == CastPacketType.Viewer && layoutId == bindings.LayoutId && session == sessionId;
        }
        catch (EndOfStreamException)
        {
            return false;
        }
    }

    private void RefreshViewer(EndPoint endPoint, float now)
    {
        Viewer viewer = new Viewer { endPoint = endPoint, lastSeen = now };
        for (int i = 0; i < viewers.Count; i++)
        {
            if (viewers[i].endPoint.Equals(endPoint))
            {
                viewers[i] = viewer;
                return;
            }
        }

        if (viewers.Count < MAX_VIEWERS)
        {
            viewers.Add(viewer);
        }
    }

    private void RemoveSilentViewers(float now)
    {
        for (int i = viewers.Count - 1; i >= 0; i--)
        {
            if (now - viewers[i].lastSeen > viewerTimeout)
            {
                viewers.RemoveAt(i);
            }
        }
    }

    private void CloseSocket()
    {
        viewers.Clear();
        if (socket == null)
        {
            return;
        }

        socket.Close();
        socket = null;
    }
}
