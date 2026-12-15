using System;
using System.Collections;
using System.Text;
using SmartFactory.Twin.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace SmartFactory.Twin
{
    public sealed class TwinRestClient
    {
        [Serializable]
        private class EquipmentViewList
        {
            public EquipmentView[] items = null;
        }

        [Serializable]
        private class CommandViewList
        {
            public TwinCommandView[] items = null;
        }

        [Serializable]
        private class ProblemBody
        {
            public string detail = null;
        }

        private readonly string baseUrl;

        public string Token { get; private set; }
        public string Username { get; private set; }
        public QualityKpi Kpi { get; private set; }
        public string LastError { get; private set; }
        public bool Busy { get; private set; }
        public DateTime? KpiAt { get; private set; }
        public string BaseUrl => baseUrl;
        public bool LoggedIn => !string.IsNullOrEmpty(Token);

        public TwinRestClient(string baseUrl)
        {
            this.baseUrl = baseUrl?.TrimEnd('/');
        }

        public IEnumerator Login(string username, string password, Action onSuccess = null)
        {
            if (baseUrl == null)
            {
                LastError = "서버 URL 오류";
                yield break;
            }
            Busy = true;
            var body = JsonUtility.ToJson(new TokenRequest { username = username, password = password });
            using (var req = Request("POST", "/api/auth/token", body, false))
            {
                yield return req.SendWebRequest();
                Busy = false;
                if (!Ok(req, "로그인")) yield break;
                var res = JsonUtility.FromJson<TokenResponse>(req.downloadHandler.text);
                if (res == null || string.IsNullOrEmpty(res.accessToken))
                {
                    LastError = "로그인 응답에 토큰이 없습니다";
                    yield break;
                }
                Token = res.accessToken;
                Username = username;
                LastError = null;
            }
            onSuccess?.Invoke();
        }

        public void Logout()
        {
            Token = null;
            Username = null;
            Kpi = null;
            KpiAt = null;
        }

        public IEnumerator FetchEquipments(Action<EquipmentView[]> onResult)
        {
            if (!LoggedIn) yield break;
            using (var req = Request("GET", "/api/equipments/status", null, true))
            {
                yield return req.SendWebRequest();
                if (!Ok(req, "설비 상태")) yield break;
                var list = JsonUtility.FromJson<EquipmentViewList>("{\"items\":" + req.downloadHandler.text + "}");
                onResult?.Invoke(list?.items ?? Array.Empty<EquipmentView>());
            }
        }

        public IEnumerator FetchKpi()
        {
            if (!LoggedIn) yield break;
            Busy = true;
            using (var req = Request("GET", "/api/kpi/quality", null, true))
            {
                yield return req.SendWebRequest();
                Busy = false;
                if (!Ok(req, "품질 KPI")) yield break;
                Kpi = JsonUtility.FromJson<QualityKpi>(req.downloadHandler.text);
                KpiAt = DateTime.Now;
                LastError = null;
            }
        }

        public IEnumerator FetchSnapshot(Action<TwinSnapshot> onResult, Action<long> onError)
        {
            return Send<TwinSnapshot>("GET", "/api/twin/snapshot", null, "트윈 스냅샷", onResult, onError);
        }

        public IEnumerator FetchDelta(long from, Action<TwinDeltaPage> onResult, Action<long> onError)
        {
            return Send<TwinDeltaPage>("GET", "/api/twin/delta?from=" + from + "&limit=5000", null, "트윈 델타", onResult, onError);
        }

        public IEnumerator FetchCommands(Action<TwinCommandView[]> onResult)
        {
            if (!LoggedIn) yield break;
            using (var req = Request("GET", "/api/twin/commands", null, true))
            {
                yield return req.SendWebRequest();
                if (!Ok(req, "명령 목록")) yield break;
                var list = JsonUtility.FromJson<CommandViewList>("{\"items\":" + req.downloadHandler.text + "}");
                onResult?.Invoke(list?.items ?? Array.Empty<TwinCommandView>());
            }
        }

        public IEnumerator RequestCommand(string equipId, string command, string reason, Action<TwinCommandView> onResult, Action<string> onError)
        {
            var body = JsonUtility.ToJson(new TwinCommandRequest { equipId = equipId, command = command, reason = reason });
            return SendCommand("POST", "/api/twin/commands", body, "명령 요청", onResult, onError);
        }

        public IEnumerator ApproveCommand(string id, Action<TwinCommandView> onResult, Action<string> onError)
        {
            return SendCommand("POST", "/api/twin/commands/" + UnityWebRequest.EscapeURL(id) + "/approve", "{}", "명령 승인", onResult, onError);
        }

        public IEnumerator RejectCommand(string id, string reason, Action<TwinCommandView> onResult, Action<string> onError)
        {
            var body = "{\"reason\":\"" + Escape(reason) + "\"}";
            return SendCommand("POST", "/api/twin/commands/" + UnityWebRequest.EscapeURL(id) + "/reject", body, "명령 반려", onResult, onError);
        }

        private IEnumerator SendCommand(string method, string path, string json, string what,
                                        Action<TwinCommandView> onResult, Action<string> onError)
        {
            if (!LoggedIn)
            {
                onError?.Invoke("로그인이 필요합니다");
                yield break;
            }
            using (var req = Request(method, path, json, true))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    onResult?.Invoke(JsonUtility.FromJson<TwinCommandView>(req.downloadHandler.text));
                    yield break;
                }
                if (req.responseCode == 401) Token = null;
                string detail = null;
                try
                {
                    detail = JsonUtility.FromJson<ProblemBody>(req.downloadHandler?.text ?? "{}")?.detail;
                }
                catch (ArgumentException)
                {
                }
                onError?.Invoke($"{what} 실패: HTTP {req.responseCode}{(string.IsNullOrEmpty(detail) ? "" : " " + detail)}");
            }
        }

        private IEnumerator Send<T>(string method, string path, string json, string what, Action<T> onResult, Action<long> onError)
            where T : class
        {
            if (!LoggedIn)
            {
                onError?.Invoke(401);
                yield break;
            }
            using (var req = Request(method, path, json, true))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (req.responseCode == 401) Token = null;
                    if (req.responseCode != 410) LastError = $"{what} 실패: {(req.responseCode > 0 ? "HTTP " + req.responseCode : req.error)}";
                    onError?.Invoke(req.responseCode);
                    yield break;
                }
                T result = null;
                try
                {
                    result = JsonUtility.FromJson<T>(req.downloadHandler.text);
                }
                catch (ArgumentException e)
                {
                    LastError = $"{what} 파싱 실패: {e.Message}";
                }
                if (result == null)
                {
                    onError?.Invoke(-1);
                    yield break;
                }
                onResult?.Invoke(result);
            }
        }

        private UnityWebRequest Request(string method, string path, string json, bool auth)
        {
            var req = new UnityWebRequest(baseUrl + path, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = 10 };
            if (json != null)
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            if (auth) req.SetRequestHeader("Authorization", "Bearer " + Token);
            return req;
        }

        private bool Ok(UnityWebRequest req, string what)
        {
            if (req.result == UnityWebRequest.Result.Success) return true;
            if (req.responseCode == 401) Token = null;
            LastError = $"{what} 실패: {(req.responseCode > 0 ? "HTTP " + req.responseCode : req.error)}";
            return false;
        }

        private static string Escape(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}