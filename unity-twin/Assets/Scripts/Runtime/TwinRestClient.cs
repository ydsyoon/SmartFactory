using System;
using System.Collections;
using System.Text;
using SmartFactory.Twin.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace SmartFactory.Twin
{
    /// <summary>core-api REST 호출 (JWT 발급 → 설비 현재상태, 품질 KPI). 코루틴은 호출한 MonoBehaviour 에서 돌린다.</summary>
    public sealed class TwinRestClient
    {
        [Serializable]
        private class EquipmentViewList
        {
            public EquipmentView[] items = null;
        }

        private readonly string baseUrl;

        public string Token { get; private set; }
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
                LastError = null;
            }
            onSuccess?.Invoke();
        }

        public void Logout()
        {
            Token = null;
            Kpi = null;
            KpiAt = null;
        }

        /// <summary>설비 현재상태 (STOMP 첫 보고 전 초기 표시용)</summary>
        public IEnumerator FetchEquipments(Action<EquipmentView[]> onResult)
        {
            if (!LoggedIn) yield break;
            using (var req = Request("GET", "/api/equipments/status", null, true))
            {
                yield return req.SendWebRequest();
                if (!Ok(req, "설비 상태")) yield break;
                // JsonUtility 는 최상위 배열을 못 읽어 감싼다.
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
            if (req.responseCode == 401) Token = null; // 만료/무효 토큰은 다시 로그인
            LastError = $"{what} 실패: {(req.responseCode > 0 ? "HTTP " + req.responseCode : req.error)}";
            return false;
        }
    }
}
