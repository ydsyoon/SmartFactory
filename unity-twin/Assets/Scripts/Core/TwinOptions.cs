using System;

namespace SmartFactory.Twin.Core
{
    public enum FeedMode
    {
        /// <summary>서버 연결을 시도하고, 연결이 안 되는 동안 데모 피드를 보여준다.</summary>
        Auto,
        Live,
        Demo,
    }

    /// <summary>실행 옵션. 빌드된 플레이어는 명령행 인자로 덮어쓴다.</summary>
    public sealed class TwinOptions
    {
        public string ServerUrl { get; set; } = "ws://localhost:8080/ws";
        public FeedMode Mode { get; set; } = FeedMode.Auto;
        public string Username { get; set; } = "operator";
        public string Password { get; set; } = "";

        /// <summary>-twinServer ws://host:8080/ws -twinMode live|demo|auto -twinUser operator -twinPassword ****</summary>
        public void ApplyArgs(string[] args)
        {
            if (args == null) return;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                string value = args[i + 1];
                switch (args[i].ToLowerInvariant())
                {
                    case "-twinserver": ServerUrl = value; i++; break;
                    case "-twinuser": Username = value; i++; break;
                    case "-twinpassword": Password = value; i++; break;
                    case "-twinmode":
                        if (Enum.TryParse(value, true, out FeedMode mode)) Mode = mode;
                        i++;
                        break;
                }
            }
        }

        /// <summary>ws://host:8080/ws → http://host:8080 (REST 호출용)</summary>
        public static string HttpBase(string wsUrl)
        {
            if (!Uri.TryCreate(wsUrl, UriKind.Absolute, out var uri)) return null;
            string scheme = uri.Scheme == "wss" ? "https" : uri.Scheme == "ws" ? "http" : uri.Scheme;
            string path = uri.AbsolutePath.TrimEnd('/');
            if (path.EndsWith("/ws", StringComparison.Ordinal)) path = path.Substring(0, path.Length - 3);
            return scheme + "://" + uri.Authority + path;
        }

        /// <summary>
        /// WebSocket 접속용 URL. Unity Mono 의 Dns 조회는 Windows 호스트명 등에 비ASCII(한글)가 있으면
        /// "Illegal byte sequence" 로 실패하므로 localhost 는 127.0.0.1 로 바꿔 DNS 조회를 피한다.
        /// </summary>
        public static string SocketUrl(string wsUrl)
        {
            if (!Uri.TryCreate(wsUrl, UriKind.Absolute, out var uri)) return wsUrl;
            if (!string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)) return wsUrl;
            return new UriBuilder(uri) { Host = "127.0.0.1" }.Uri.ToString();
        }
    }
}
