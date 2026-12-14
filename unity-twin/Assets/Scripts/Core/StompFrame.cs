using System;
using System.Collections.Generic;
using System.Text;

namespace SmartFactory.Twin.Core
{
    /// <summary>STOMP 1.2 프레임 인코딩/파싱 (WebSocket 텍스트 메시지 1개 = 프레임 1개).</summary>
    public sealed class StompFrame
    {
        public const char Null = '\0';

        public string Command { get; }
        public IReadOnlyDictionary<string, string> Headers { get; }
        public string Body { get; }

        public StompFrame(string command, IReadOnlyDictionary<string, string> headers, string body)
        {
            Command = command;
            Headers = headers;
            Body = body ?? "";
        }

        public string Header(string name) => Headers.TryGetValue(name, out var v) ? v : null;

        /// <param name="bearerToken">있으면 Authorization: Bearer 헤더로 보낸다 (core-api 가 CONNECT 에서 JWT 를 검증).</param>
        public static string Connect(string host, string heartBeat = "0,0", string bearerToken = null)
        {
            var headers = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("accept-version", "1.2"),
                new KeyValuePair<string, string>("host", host),
                new KeyValuePair<string, string>("heart-beat", heartBeat),
            };
            if (!string.IsNullOrEmpty(bearerToken))
            {
                headers.Add(new KeyValuePair<string, string>("Authorization", "Bearer " + bearerToken));
            }
            return Encode("CONNECT", headers);
        }

        public static string Subscribe(string id, string destination) =>
            Encode("SUBSCRIBE", new[]
            {
                new KeyValuePair<string, string>("id", id),
                new KeyValuePair<string, string>("destination", destination),
            });

        public static string Disconnect() => Encode("DISCONNECT", Array.Empty<KeyValuePair<string, string>>());

        public static string Encode(string command, IEnumerable<KeyValuePair<string, string>> headers, string body = "")
        {
            bool escape = command != "CONNECT" && command != "CONNECTED";
            var sb = new StringBuilder(command).Append('\n');
            foreach (var h in headers)
            {
                sb.Append(escape ? EscapeHeader(h.Key) : h.Key).Append(':')
                  .Append(escape ? EscapeHeader(h.Value) : h.Value).Append('\n');
            }
            return sb.Append('\n').Append(body).Append(Null).ToString();
        }

        /// <returns>프레임이 아니면(heart-beat 개행 등) false</returns>
        public static bool TryParse(string raw, out StompFrame frame)
        {
            frame = null;
            if (string.IsNullOrEmpty(raw)) return false;

            int start = 0;
            while (start < raw.Length && (raw[start] == '\n' || raw[start] == '\r')) start++;
            int end = raw.IndexOf(Null, start);
            if (end < 0) end = raw.Length;
            if (start >= end) return false;

            string text = raw.Substring(start, end - start);
            int headerEnd = IndexOfBlankLine(text, out int bodyStart);
            string head = headerEnd < 0 ? text : text.Substring(0, headerEnd);
            string body = headerEnd < 0 ? "" : text.Substring(bodyStart);

            string[] lines = head.Split('\n');
            string command = lines[0].TrimEnd('\r');
            bool unescape = command != "CONNECT" && command != "CONNECTED";
            var headers = new Dictionary<string, string>();
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                int idx = line.IndexOf(':');
                if (idx <= 0) continue;
                string key = line.Substring(0, idx);
                string value = line.Substring(idx + 1);
                if (unescape)
                {
                    key = UnescapeHeader(key);
                    value = UnescapeHeader(value);
                }
                // STOMP 1.2: 같은 헤더가 반복되면 첫 번째 값만 유효
                if (!headers.ContainsKey(key)) headers[key] = value;
            }

            frame = new StompFrame(command, headers, body);
            return true;
        }

        private static int IndexOfBlankLine(string text, out int bodyStart)
        {
            int lf = text.IndexOf("\n\n", StringComparison.Ordinal);
            int crlf = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (crlf >= 0 && (lf < 0 || crlf < lf))
            {
                bodyStart = crlf + 4;
                return crlf;
            }
            bodyStart = lf < 0 ? -1 : lf + 2;
            return lf;
        }

        public static string EscapeHeader(string s) =>
            s?.Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n").Replace(":", "\\c") ?? "";

        public static string UnescapeHeader(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '\\' || i + 1 >= s.Length)
                {
                    sb.Append(c);
                    continue;
                }
                char n = s[++i];
                switch (n)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'c': sb.Append(':'); break;
                    case '\\': sb.Append('\\'); break;
                    default: sb.Append('\\').Append(n); break;
                }
            }
            return sb.ToString();
        }
    }
}
