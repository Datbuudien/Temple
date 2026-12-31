using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

// Ben may tinh: nhan trang thai tu kinh, phat lai tre 1 chut de chuyen dong muot du goi toi khong deu.
// Dat scene truoc moi script khac trong khung hinh: minimap, chu thich tay cam, la roi... tu tinh theo dau va tay vua dat
[DefaultExecutionOrder(-1000)]
public class CastReceiver : MonoBehaviour
{
    // Goi UDP lon nhat: goi la tren cong nay khong lam doc loi
    private const int RECEIVE_BUFFER_SIZE = 65536;
    private const int MAX_BUFFERED = 64;
    // Dong ho phat lech qua muc nay (giay): nhay thang, khong tua dan
    private const double MAX_CLOCK_ERROR = 0.5;
    private const float REPLY_INTERVAL = 1f;

    [SerializeField] private CastBindings bindings;
    [Tooltip("Phat cham hon kinh bao lau (giay). Wi-Fi xau, hinh giat thi tang len; muon it tre thi giam.")]
    [Range(0.02f, 0.5f)]
    [SerializeField] private float playbackDelay = 0.1f;
    [Tooltip("Dong ho phat bam theo kinh nhanh co nao.")]
    [Min(0.1f)]
    [SerializeField] private float clockCorrection = 2f;
    [Tooltip("Khong nhan duoc goi nao qua muc nay (giay) = mat tin hieu.")]
    [Min(0.5f)]
    [SerializeField] private float lostAfter = 2f;

    // Goi cu nhat (dang hien) o dau
    private readonly List<CastSnapshot> buffered = new List<CastSnapshot>();
    private readonly Stack<CastSnapshot> free = new Stack<CastSnapshot>();
    private Socket socket;
    private byte[] receiveBuffer;
    private MemoryStream receiveStream;
    private BinaryReader reader;
    private MemoryStream replyStream;
    private BinaryWriter replyWriter;
    private uint sessionId;
    private bool hasSession;
    private uint lastSequence;
    private float lastPacketTime;
    private float nextReplyTime;
    private double playbackTime;
    private bool isFirstApply;

    public event Action<CastLinkState> StateChanged;

    public CastLinkState State { get; private set; } = CastLinkState.Waiting;

    void Awake()
    {
        if (bindings == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(CastReceiver)} on '{name}' needs Bindings assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        receiveBuffer = new byte[RECEIVE_BUFFER_SIZE];
        receiveStream = new MemoryStream(receiveBuffer);
        reader = new BinaryReader(receiveStream);
        replyStream = new MemoryStream();
        replyWriter = new BinaryWriter(replyStream);
    }

    void OnEnable()
    {
        if (bindings == null)
        {
            return;
        }

        OpenSocket();
    }

    void OnDisable()
    {
        AudioListener.pause = false;
        if (socket == null)
        {
            return;
        }

        socket.Close();
        socket = null;
    }

    void Start()
    {
        bindings.HideAll();
    }

    void Update()
    {
        if (socket == null)
        {
            return;
        }

        float now = Time.unscaledTime;
        ReceivePackets(now);
        if (hasSession && now - lastPacketTime > lostAfter)
        {
            // Giu nguyen hinh cuoi; kinh nao len tieng truoc thi nhan kinh do
            hasSession = false;
            SetState(CastLinkState.Lost);
        }

        Play();
    }

    private void OpenSocket()
    {
        try
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            socket.Bind(new IPEndPoint(IPAddress.Any, CastProtocol.VIEWER_PORT));
        }
        catch (SocketException)
        {
            socket.Close();
            socket = null;
            SetState(CastLinkState.PortBusy);
        }
    }

    private void ReceivePackets(float now)
    {
        while (socket.Available > 0)
        {
            EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
            // Keo dai MemoryStream la no xoa trang phan moi them: phai keo het co TRUOC khi nhan, sau khi nhan chi duoc thu ngan
            receiveStream.SetLength(RECEIVE_BUFFER_SIZE);
            int length;
            try
            {
                length = socket.ReceiveFrom(receiveBuffer, ref sender);
            }
            catch (SocketException)
            {
                // Windows bao "kinh da dong cong" qua lan doc ke tiep: bo qua, doc tiep o khung hinh sau
                return;
            }

            receiveStream.SetLength(length);
            receiveStream.Position = 0;
            try
            {
                HandlePacket(sender, now);
            }
            catch (Exception exception) when (exception is IOException || exception is FormatException || exception is ArgumentException)
            {
                // Goi bi cat cut hoac cua chuong trinh khac: bo
            }
        }
    }

    private void HandlePacket(EndPoint sender, float now)
    {
        if (!CastProtocol.TryReadHeader(reader, out byte version, out CastPacketType type, out int layoutId, out uint session))
        {
            return;
        }

        if (version != CastProtocol.VERSION || layoutId != bindings.LayoutId)
        {
            if (!hasSession)
            {
                SetState(CastLinkState.VersionMismatch);
            }

            return;
        }

        // Dang xem 1 kinh thi khong nhay sang kinh khac trong cung mang
        if (hasSession && session != sessionId)
        {
            return;
        }

        if (type == CastPacketType.Hello)
        {
            Reply(sender, session);
        }
        else if (type == CastPacketType.State)
        {
            ReceiveState(sender, session, now);
        }
    }

    private void ReceiveState(EndPoint sender, uint session, float now)
    {
        CastSnapshot snapshot = free.Count > 0 ? free.Pop() : bindings.CreateSnapshot();
        bool isUsable = false;
        try
        {
            isUsable = snapshot.Read(reader) && (!hasSession || snapshot.Sequence > lastSequence);
        }
        finally
        {
            if (!isUsable)
            {
                free.Push(snapshot);
            }
        }

        if (!isUsable)
        {
            return;
        }

        if (!hasSession)
        {
            StartSession(session, snapshot);
        }

        lastSequence = snapshot.Sequence;
        lastPacketTime = now;
        buffered.Add(snapshot);
        if (buffered.Count > MAX_BUFFERED)
        {
            RemoveOldest();
        }

        bindings.ApplyText(snapshot.TextIndex, snapshot.Text);
        if (now >= nextReplyTime)
        {
            nextReplyTime = now + REPLY_INTERVAL;
            Reply(sender, session);
        }
    }

    private void StartSession(uint session, CastSnapshot first)
    {
        while (buffered.Count > 0)
        {
            RemoveOldest();
        }

        sessionId = session;
        hasSession = true;
        playbackTime = first.Time - playbackDelay;
        isFirstApply = true;
        SetState(CastLinkState.Connected);
    }

    private void Reply(EndPoint target, uint session)
    {
        replyStream.SetLength(0);
        CastProtocol.WriteHeader(replyWriter, CastPacketType.Viewer, bindings.LayoutId, session);
        try
        {
            socket.SendTo(replyStream.GetBuffer(), 0, (int)replyStream.Length, SocketFlags.None, target);
        }
        catch (SocketException)
        {
            // Mang vua doi: kinh hoi lai sau 1 giay
        }
    }

    private void Play()
    {
        if (buffered.Count == 0)
        {
            return;
        }

        AdvanceClock();
        while (buffered.Count > 1 && buffered[1].Time <= playbackTime)
        {
            RemoveOldest();
        }

        CastSnapshot from = buffered[0];
        CastSnapshot to = buffered.Count > 1 ? buffered[1] : from;
        double span = to.Time - from.Time;
        float blend = span > 0 ? Mathf.Clamp01((float)((playbackTime - from.Time) / span)) : 0f;
        bindings.Apply(from, to, blend, isFirstApply);
        isFirstApply = false;
        // Mat tin hieu thuong la khach vua thao kinh, tren kinh thuyet minh cung dang dung: may tinh khong doc tiep 1 minh
        AudioListener.pause = from.IsAudioPaused || !hasSession;
    }

    // Dong ho 2 may khong giong nhau va goi toi khong deu: chay theo dong ho cua may tinh, keo nhe ve moc "goi moi nhat tru do tre"
    private void AdvanceClock()
    {
        double newest = buffered[buffered.Count - 1].Time;
        playbackTime += Time.unscaledDeltaTime;
        double error = newest - playbackDelay - playbackTime;
        if (Math.Abs(error) > MAX_CLOCK_ERROR)
        {
            playbackTime += error;
        }
        else
        {
            playbackTime += error * (1f - Mathf.Exp(-clockCorrection * Time.unscaledDeltaTime));
        }

        playbackTime = Math.Min(playbackTime, newest);
    }

    private void RemoveOldest()
    {
        free.Push(buffered[0]);
        buffered.RemoveAt(0);
    }

    private void SetState(CastLinkState newState)
    {
        if (newState == State)
        {
            return;
        }

        State = newState;
        StateChanged?.Invoke(newState);
    }
}
