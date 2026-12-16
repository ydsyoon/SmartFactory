using System;

namespace SmartFactory.Twin.Core
{
    public enum FeedMode
    {
        Auto,
        Live,
        Demo,
    }

    public enum VisualStyle
    {
        Realistic,
        Simple,
    }

    public sealed class TwinOptions
    {
        public string ServerUrl { get; set; } = "ws://localhost:8080/ws";
        public FeedMode Mode { get; set; } = FeedMode.Auto;
        public VisualStyle Visual { get; set; } = VisualStyle.Realistic;
        public string Username { get; set; } = "operator";
        public string Password { get; set; } = "";
        public string CaptureDir { get; set; }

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
                    case "-twincapture": CaptureDir = value; i++; break;
                    case "-twinmode":
                        if (Enum.TryParse(value, true, out FeedMode mode)) Mode = mode;
                        i++;
                        break;
                    case "-twinvisual":
                        if (Enum.TryParse(value, true, out VisualStyle visual)) Visual = visual;
                        i++;
                        break;
                }
            }
        }

        public static string HttpBase(string wsUrl)
        {
            if (!Uri.TryCreate(wsUrl, UriKind.Absolute, out var uri)) return null;
            string scheme = uri.Scheme == "wss" ? "https" : uri.Scheme == "ws" ? "http" : uri.Scheme;
            string path = uri.AbsolutePath.TrimEnd('/');
            if (path.EndsWith("/ws", StringComparison.Ordinal)) path = path.Substring(0, path.Length - 3);
            return scheme + "://" + uri.Authority + path;
        }

        public static string SocketUrl(string wsUrl)
        {
            if (!Uri.TryCreate(wsUrl, UriKind.Absolute, out var uri)) return wsUrl;
            if (!string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)) return wsUrl;
            return new UriBuilder(uri) { Host = "127.0.0.1" }.Uri.ToString();
        }
    }
}
