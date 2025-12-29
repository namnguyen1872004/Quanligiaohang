using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace WedNightFury.Services
{
    public interface IMoMoPaymentService
    {
        Task<string> CreatePaymentAsync(int draftId, string orderCode, decimal amount, CancellationToken ct);

        // Verify chữ ký callback (Return/IPN).
        bool VerifyReturnSignature(IQueryCollection query, out string error);
        bool VerifyIpnSignature(JsonElement root, out string error);
    }

    public class MoMoPaymentService : IMoMoPaymentService
    {
        private readonly HttpClient _http;
        private readonly MoMoSettings _cfg;

        public MoMoPaymentService(HttpClient http, IOptions<MoMoSettings> cfg)
        {
            _http = http;
            _cfg = cfg.Value;
        }

        public async Task<string> CreatePaymentAsync(int draftId, string orderCode, decimal amount, CancellationToken ct)
        {
            var requestId = Guid.NewGuid().ToString("N");
            var momoOrderId = $"DRAFT_{draftId}_{DateTime.Now:yyyyMMddHHmmss}";
            var orderInfo = $"Thanh toán phí ship đơn {orderCode}";
            var extraData = "";
            var requestType = "captureWallet";

            var raw =
                $"accessKey={_cfg.AccessKey}" +
                $"&amount={(long)decimal.Round(amount, 0)}" +
                $"&extraData={extraData}" +
                $"&ipnUrl={_cfg.NotifyUrl}" +
                $"&orderId={momoOrderId}" +
                $"&orderInfo={orderInfo}" +
                $"&partnerCode={_cfg.PartnerCode}" +
                $"&redirectUrl={_cfg.ReturnUrl}" +
                $"&requestId={requestId}" +
                $"&requestType={requestType}";

            var signature = HmacSha256(_cfg.SecretKey, raw);

            var payload = new
            {
                partnerCode = _cfg.PartnerCode,
                accessKey = _cfg.AccessKey,
                requestId = requestId,
                amount = (long)decimal.Round(amount, 0),
                orderId = momoOrderId,
                orderInfo = orderInfo,
                redirectUrl = _cfg.ReturnUrl,
                ipnUrl = _cfg.NotifyUrl,
                extraData = extraData,
                requestType = requestType,
                signature = signature,
                lang = "vi"
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, _cfg.Endpoint);
            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using var res = await _http.SendAsync(req, ct);
            var json = await res.Content.ReadAsStringAsync(ct);

            if (!res.IsSuccessStatusCode)
                throw new Exception($"MoMo create failed: HTTP {(int)res.StatusCode} - {json}");

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("payUrl", out var payUrlEl))
            {
                var payUrl = payUrlEl.GetString();
                if (!string.IsNullOrWhiteSpace(payUrl))
                    return payUrl!;
            }

            throw new Exception($"MoMo không trả payUrl. Response: {json}");
        }

        public bool VerifyReturnSignature(IQueryCollection query, out string error)
        {
            error = "";

            var signature = query["signature"].ToString();
            if (string.IsNullOrWhiteSpace(signature))
            {
                error = "Missing signature";
                return false;
            }

            string Get(string key) => query[key].ToString() ?? "";

            var raw = BuildCallbackRaw(
                accessKey: _cfg.AccessKey,
                amount: Get("amount"),
                extraData: Get("extraData"),
                message: Get("message"),
                orderId: Get("orderId"),
                orderInfo: Get("orderInfo"),
                orderType: Get("orderType"),
                partnerCode: Get("partnerCode"),
                payType: Get("payType"),
                requestId: Get("requestId"),
                responseTime: Get("responseTime"),
                resultCode: Get("resultCode"),
                transId: Get("transId")
            );

            var expected = HmacSha256(_cfg.SecretKey, raw);

            if (!FixedTimeEquals(signature.Trim().ToLowerInvariant(), expected.ToLowerInvariant()))
            {
                error = "Invalid signature";
                return false;
            }

            return true;
        }

        public bool VerifyIpnSignature(JsonElement root, out string error)
        {
            error = "";

            if (!root.TryGetProperty("signature", out var sigEl))
            {
                error = "Missing signature";
                return false;
            }

            var signature = sigEl.GetString();
            if (string.IsNullOrWhiteSpace(signature))
            {
                error = "Missing signature";
                return false;
            }

            string Get(string key)
                => root.TryGetProperty(key, out var v) ? (v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : v.ToString() ?? "") : "";

            var raw = BuildCallbackRaw(
                accessKey: _cfg.AccessKey,
                amount: Get("amount"),
                extraData: Get("extraData"),
                message: Get("message"),
                orderId: Get("orderId"),
                orderInfo: Get("orderInfo"),
                orderType: Get("orderType"),
                partnerCode: Get("partnerCode"),
                payType: Get("payType"),
                requestId: Get("requestId"),
                responseTime: Get("responseTime"),
                resultCode: Get("resultCode"),
                transId: Get("transId")
            );

            var expected = HmacSha256(_cfg.SecretKey, raw);

            if (!FixedTimeEquals(signature.Trim().ToLowerInvariant(), expected.ToLowerInvariant()))
            {
                error = "Invalid signature";
                return false;
            }

            return true;
        }

        private static string BuildCallbackRaw(
            string accessKey,
            string amount,
            string extraData,
            string message,
            string orderId,
            string orderInfo,
            string orderType,
            string partnerCode,
            string payType,
            string requestId,
            string responseTime,
            string resultCode,
            string transId
        )
        {
            return
                $"accessKey={accessKey}" +
                $"&amount={amount}" +
                $"&extraData={extraData}" +
                $"&message={message}" +
                $"&orderId={orderId}" +
                $"&orderInfo={orderInfo}" +
                $"&orderType={orderType}" +
                $"&partnerCode={partnerCode}" +
                $"&payType={payType}" +
                $"&requestId={requestId}" +
                $"&responseTime={responseTime}" +
                $"&resultCode={resultCode}" +
                $"&transId={transId}";
        }

        private static string HmacSha256(string key, string data)
        {
            var keyBytes = Encoding.UTF8.GetBytes(key);
            var dataBytes = Encoding.UTF8.GetBytes(data);
            using var hmac = new HMACSHA256(keyBytes);
            return BitConverter.ToString(hmac.ComputeHash(dataBytes)).Replace("-", "").ToLowerInvariant();
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            var ba = Encoding.UTF8.GetBytes(a ?? "");
            var bb = Encoding.UTF8.GetBytes(b ?? "");
            return CryptographicOperations.FixedTimeEquals(ba, bb);
        }
    }
}
