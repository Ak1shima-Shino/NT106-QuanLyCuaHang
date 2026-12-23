using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RetailClient.Helpers;
using System;
using System.Configuration;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace RetailClient.Services
{
    internal sealed class RetailApiException : Exception
    {
        public HttpStatusCode Status { get; }

        public RetailApiException(HttpStatusCode status, string message) : base(message)
        {
            Status = status;
        }
    }

    internal static class RetailApi
    {
        internal static readonly HttpClient Http = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        })
        {
            BaseAddress = new Uri((Environment.GetEnvironmentVariable("RETAIL_API_URL")
                ?? ConfigurationManager.AppSettings["RetailApiUrl"]).TrimEnd('/') + "/"),
            // WordPress on Laragon can take longer to respond on its first request.
            Timeout = TimeSpan.FromSeconds(60)
        };

        internal static Task<JObject> Get(string route)
        {
            return Send(HttpMethod.Get, route);
        }

        internal static Task<JObject> Post(string route, object body, string key = null)
        {
            return Send(HttpMethod.Post, route, body, key);
        }

        internal static async Task<JObject> UploadImage(string route, string filename)
        {
            using (var file = File.OpenRead(filename))
            using (var body = new MultipartFormDataContent())
            {
                body.Add(new StreamContent(file), "image", Path.GetFileName(filename));
                return await Send(HttpMethod.Post, route, body);
            }
        }

        internal static async Task<JObject> Send(HttpMethod method, string route, object body = null, string key = null)
        {
            using (var request = new HttpRequestMessage(method, route))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", SessionManager.AccessToken);
                if (key != null)
                    request.Headers.Add("Idempotency-Key", key);
                if (body != null)
                    request.Content = body as HttpContent ??
                        new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");

                using (var response = await Http.SendAsync(request))
                {
                    var text = await response.Content.ReadAsStringAsync();
                    JObject result = null;
                    try { result = JObject.Parse(text); }
                    catch (JsonException) { }

                    if (response.StatusCode == HttpStatusCode.Unauthorized)
                        throw new UnauthorizedAccessException("Phiên đăng nhập đã hết hạn hoặc đã bị thu hồi.");

                    if (!response.IsSuccessStatusCode || result?.Value<bool?>("success") != true)
                        throw new RetailApiException(response.StatusCode,
                            result?.Value<string>("message") ?? "Máy chủ không trả về dữ liệu hợp lệ.");

                    return result;
                }
            }
        }

        internal static decimal Money(JToken token)
        {
            decimal amount;
            return decimal.TryParse((string)token, NumberStyles.Number, CultureInfo.InvariantCulture, out amount)
                ? amount : 0m;
        }

        internal static string Query(string value)
        {
            return Uri.EscapeDataString(value ?? "");
        }
    }
}
