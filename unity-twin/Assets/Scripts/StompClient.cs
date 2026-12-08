using System;
using System.Collections.Generic;
using System.Text;
using NativeWebSocket;
using UnityEngine;

/// <summary>NativeWebSocket 기반 최소 STOMP 1.2 클라이언트 (CONNECT / SUBSCRIBE / MESSAGE).</summary>
public class StompClient
{
    private const char Null = '\0';
    private readonly WebSocket socket;
    private readonly Dictionary<string, Action<string>> handlers = new();
    private int subscriptionSeq;

    public bool Connected { get; private set; }

    public StompClient(string url)
    {
        socket = new WebSocket(url, new Dictionary<string, string> { { "Sec-WebSocket-Protocol", "v12.stomp" } });
        socket.OnOpen += () => Send("CONNECT", new Dictionary<string, string> { { "accept-version", "1.2" }, { "heart-beat", "0,0" } });
        socket.OnMessage += OnBytes;
        socket.OnClose += code => { Connected = false; Debug.LogWarning($"STOMP 연결 종료: {code}"); };
        socket.OnError += err => Debug.LogError($"STOMP 오류: {err}");
    }

    public async void Connect() => await socket.Connect();

    public async void Close() => await socket.Close();

    /// <summary>Update()에서 매 프레임 호출 (WebGL 외 플랫폼의 메시지 큐 처리).</summary>
    public void Dispatch()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        socket.DispatchMessageQueue();
#endif
    }

    public void Subscribe(string destination, Action<string> handler)
    {
        string id = "sub-" + subscriptionSeq++;
        handlers[id] = handler;
        if (Connected)
        {
            Send("SUBSCRIBE", new Dictionary<string, string> { { "id", id }, { "destination", destination } });
        }
        else
        {
            pending.Add((id, destination));
        }
    }

    private readonly List<(string id, string destination)> pending = new();

    private void OnBytes(byte[] bytes)
    {
        string frame = Encoding.UTF8.GetString(bytes).TrimEnd(Null, '\n');
        if (frame.Length == 0) return; // heart-beat
        int headerEnd = frame.IndexOf("\n\n", StringComparison.Ordinal);
        string head = headerEnd < 0 ? frame : frame[..headerEnd];
        string body = headerEnd < 0 ? "" : frame[(headerEnd + 2)..];
        string[] lines = head.Split('\n');
        string command = lines[0];
        var headers = new Dictionary<string, string>();
        for (int i = 1; i < lines.Length; i++)
        {
            int idx = lines[i].IndexOf(':');
            if (idx > 0) headers[lines[i][..idx]] = lines[i][(idx + 1)..];
        }

        switch (command)
        {
            case "CONNECTED":
                Connected = true;
                foreach (var (id, destination) in pending)
                    Send("SUBSCRIBE", new Dictionary<string, string> { { "id", id }, { "destination", destination } });
                pending.Clear();
                break;
            case "MESSAGE":
                if (headers.TryGetValue("subscription", out var sub) && handlers.TryGetValue(sub, out var handler))
                    handler(body);
                break;
            case "ERROR":
                Debug.LogError($"STOMP ERROR: {headers.GetValueOrDefault("message")} {body}");
                break;
        }
    }

    private async void Send(string command, Dictionary<string, string> headers)
    {
        var sb = new StringBuilder(command).Append('\n');
        foreach (var h in headers) sb.Append(h.Key).Append(':').Append(h.Value).Append('\n');
        sb.Append('\n').Append(Null);
        await socket.SendText(sb.ToString());
    }
}
