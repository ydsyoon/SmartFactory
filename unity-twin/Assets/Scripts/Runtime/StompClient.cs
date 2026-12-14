using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using NativeWebSocket;
using SmartFactory.Twin.Core;
using UnityEngine;

namespace SmartFactory.Twin
{
    /// <summary>
    /// NativeWebSocket 위의 최소 STOMP 1.2 클라이언트 (CONNECT / SUBSCRIBE / MESSAGE / 자동 재연결).
    /// 콜백은 모두 Tick() 을 호출한 메인 스레드에서 실행된다.
    /// </summary>
    public sealed class StompClient
    {
        public enum ConnectionState
        {
            Disconnected,
            Connecting,
            Connected,
        }

        private const double MinBackoff = 2;
        private const double MaxBackoff = 15;

        private readonly string url;
        private readonly string host;
        private readonly List<KeyValuePair<string, string>> subscriptions = new List<KeyValuePair<string, string>>();
        private readonly Dictionary<string, Action<string>> handlers = new Dictionary<string, Action<string>>();
        private readonly ConcurrentQueue<Action> pending = new ConcurrentQueue<Action>();
        private WebSocket socket;
        private double now;
        private double reconnectAt;
        private double backoff = MinBackoff;
        private bool closed;

        public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
        public string LastError { get; private set; }
        public string Url => url;

        public event Action Connected;
        public event Action Disconnected;

        /// <summary>CONNECT 시 보낼 JWT (없으면 null). 서버가 인증을 요구하면 로그인 전에는 ERROR 로 거부된다.</summary>
        public Func<string> TokenProvider { get; set; }

        public StompClient(string url)
        {
            this.url = url;
            host = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : "localhost";
        }

        public void Subscribe(string destination, Action<string> handler)
        {
            string id = "sub-" + subscriptions.Count;
            subscriptions.Add(new KeyValuePair<string, string>(id, destination));
            handlers[id] = handler;
            if (State == ConnectionState.Connected) Send(StompFrame.Subscribe(id, destination));
        }

        /// <summary>매 프레임 호출: 수신 큐 처리와 재연결.</summary>
        public void Tick(double time)
        {
            now = time;
#if !UNITY_WEBGL || UNITY_EDITOR
            socket?.DispatchMessageQueue();
#endif
            while (pending.TryDequeue(out var action)) action();

            if (!closed && State == ConnectionState.Disconnected && now >= reconnectAt) Open();
        }

        public void Close()
        {
            closed = true;
            var ws = socket;
            socket = null;
            if (ws == null) return;
            try
            {
                if (State == ConnectionState.Connected) _ = ws.SendText(StompFrame.Disconnect());
                _ = ws.Close();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"STOMP 종료 중 오류: {e.Message}");
            }
            State = ConnectionState.Disconnected;
        }

        /// <summary>인증 정보가 바뀌었을 때(로그인 직후) 백오프를 무시하고 즉시 다시 연결한다.</summary>
        public void Reconnect()
        {
            if (closed) return;
            var ws = socket;
            bool wasConnected = State == ConnectionState.Connected;
            socket = null;
            State = ConnectionState.Disconnected;
            backoff = MinBackoff;
            reconnectAt = now;
            if (ws != null)
            {
                try
                {
                    _ = ws.Close();
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"STOMP 재연결 중 오류: {e.Message}");
                }
            }
            if (wasConnected) Disconnected?.Invoke();
        }

        private void Open()
        {
            WebSocket ws;
            try
            {
                ws = new WebSocket(TwinOptions.SocketUrl(url), "v12.stomp");
            }
            catch (Exception e)
            {
                LastError = e.Message;
                closed = true; // 잘못된 URL 은 재시도해도 같다
                Debug.LogError($"STOMP URL 오류 {url}: {e.Message}");
                return;
            }

            socket = ws;
            State = ConnectionState.Connecting;
            ws.OnOpen += () => pending.Enqueue(() =>
            {
                if (socket == ws) Send(StompFrame.Connect(host, bearerToken: TokenProvider?.Invoke()));
            });
            ws.OnMessage += bytes =>
            {
                string text = Encoding.UTF8.GetString(bytes);
                pending.Enqueue(() => OnText(ws, text));
            };
            ws.OnError += err => pending.Enqueue(() =>
            {
                if (err != LastError) Debug.LogWarning($"STOMP 연결 오류 {url}: {err}");
                LastError = err;
            });
            ws.OnClose += code => pending.Enqueue(() => OnClosed(ws, code));
            _ = ws.Connect();
        }

        private void OnText(WebSocket ws, string text)
        {
            if (ws != socket || !StompFrame.TryParse(text, out var frame)) return;
            switch (frame.Command)
            {
                case "CONNECTED":
                    State = ConnectionState.Connected;
                    backoff = MinBackoff;
                    LastError = null;
                    foreach (var s in subscriptions) Send(StompFrame.Subscribe(s.Key, s.Value));
                    Connected?.Invoke();
                    break;
                case "MESSAGE":
                    var sub = frame.Header("subscription");
                    if (sub != null && handlers.TryGetValue(sub, out var handler))
                    {
                        try
                        {
                            handler(frame.Body);
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning($"STOMP 메시지 처리 실패 ({frame.Header("destination")}): {e.Message}");
                        }
                    }
                    break;
                case "ERROR":
                    LastError = frame.Header("message") ?? frame.Body;
                    Debug.LogError($"STOMP ERROR: {LastError}");
                    break;
            }
        }

        private void OnClosed(WebSocket ws, WebSocketCloseCode code)
        {
            if (ws != socket) return;
            bool wasConnected = State == ConnectionState.Connected;
            socket = null;
            State = ConnectionState.Disconnected;
            reconnectAt = now + backoff;
            backoff = Math.Min(backoff * 2, MaxBackoff);
            if (LastError == null) LastError = "연결 종료: " + code;
            if (wasConnected) Disconnected?.Invoke();
        }

        private void Send(string frame)
        {
            var ws = socket;
            if (ws == null) return;
            try
            {
                _ = ws.SendText(frame);
            }
            catch (Exception e)
            {
                LastError = e.Message;
            }
        }
    }
}
