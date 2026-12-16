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
        public float[] View { get; set; }
        public float TourWarmup { get; set; } = -1f;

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
                    case "-twinview":
                        View = ParseView(value) ?? View;
                        i++;
                        break;
                    case "-twintour":
                        if (float.TryParse(value, System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out float warmup) &&
                            warmup >= 0f && !float.IsInfinity(warmup))
                            TourWarmup = warmup;
                        i++;
                        break;
                }
            }
        }

        public static float[] ParseView(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string[] parts = value.Split(',');
            if (parts.Length != 6) return null;
            var view = new float[6];
            for (int i = 0; i < 6; i++)
            {
                if (!float.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out view[i]) ||
                    float.IsNaN(view[i]) || float.IsInfinity(view[i]))
                    return null;
            }
            return view[5] > 0f ? view : null;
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
