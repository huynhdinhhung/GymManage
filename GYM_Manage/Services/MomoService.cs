using GYM_Manage.Data;
using GYM_Manage.Models.Momo;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace GYM_Manage.Services
{
    public class MomoService : IMomoService
    {
        private readonly IConfiguration _configuration;
        private readonly GYM_DBcontext _db;

        public MomoService(IConfiguration configuration, GYM_DBcontext db)
        {
            _configuration = configuration;
            _db = db;
        }

        public async Task<MomoPaymentResponse> CreatePaymentAsync(int maGoiTap)
        {
            var goiTap = await _db.GoiTaps
                .AsNoTracking()
                .FirstOrDefaultAsync(g => g.MaGoiTap == maGoiTap);

            if (goiTap == null)
                throw new KeyNotFoundException($"Không tìm thấy gói tập {maGoiTap}.");

            return await CreatePaymentAsync(maGoiTap.ToString(), goiTap.GiaTien);
        }

        public Task<MomoPaymentResponse> CreatePaymentAsync(string maGoiTap, decimal tongTien)
        {
            var redirectUrl = _configuration["MoMo:RedirectUrl"] ?? "";
            var ipnUrl = _configuration["MoMo:IpnUrl"] ?? "";
            return CreatePaymentAsync(int.Parse(maGoiTap), tongTien, "", redirectUrl, ipnUrl);
        }

        public async Task<MomoPaymentResponse> CreatePaymentAsync(
            int maGoiTap,
            decimal tongTien,
            string extraData,
            string redirectUrl,
            string ipnUrl)
        {
            string endpoint = _configuration["MoMo:Endpoint"] ?? "";
            string partnerCode = _configuration["MoMo:PartnerCode"] ?? "";
            string accessKey = _configuration["MoMo:AccessKey"] ?? "";
            string secretKey = _configuration["MoMo:SecretKey"] ?? "";

            if (string.IsNullOrWhiteSpace(partnerCode) ||
                string.IsNullOrWhiteSpace(accessKey) ||
                string.IsNullOrWhiteSpace(secretKey))
            {
                throw new InvalidOperationException("Chưa cấu hình thông tin MoMo (PartnerCode, AccessKey, SecretKey).");
            }

            if (string.IsNullOrWhiteSpace(redirectUrl))
                throw new InvalidOperationException("Chưa cấu hình RedirectUrl cho MoMo.");

            extraData ??= "";

            string orderId = Guid.NewGuid().ToString();
            string requestId = Guid.NewGuid().ToString();
            string orderInfo = $"Thanh toán gói tập {maGoiTap}";
            string amount = decimal.Truncate(tongTien).ToString(CultureInfo.InvariantCulture);

            Console.WriteLine("=== MoMo Debug ===");
            Console.WriteLine($"PartnerCode: {partnerCode}");
            Console.WriteLine($"AccessKey: {accessKey}");
            Console.WriteLine($"Endpoint: {endpoint}");
            Console.WriteLine($"Amount: {amount}");
            Console.WriteLine($"ExtraData: {extraData}");
            Console.WriteLine($"ExtraData Length: {extraData.Length}");
            Console.WriteLine("================");

            string rawHash =
                $"accessKey={accessKey}" +
                $"&amount={amount}" +
                $"&extraData={extraData}" +
                $"&ipnUrl={ipnUrl}" +
                $"&orderId={orderId}" +
                $"&orderInfo={orderInfo}" +
                $"&partnerCode={partnerCode}" +
                $"&redirectUrl={redirectUrl}" +
                $"&requestId={requestId}" +
                $"&requestType=captureWallet";

            Console.WriteLine($"RawHash: {rawHash}");

            string signature = SignSHA256(rawHash, secretKey);
            Console.WriteLine($"Signature: {signature}");

            var requestData = new
            {
                partnerCode,
                accessKey,
                requestId,
                amount,
                orderId,
                orderInfo,
                redirectUrl,
                ipnUrl,
                extraData,
                requestType = "captureWallet",
                signature,
                lang = "vi"
            };

            string requestJson = JsonConvert.SerializeObject(requestData);
            Console.WriteLine($"Request JSON: {requestJson}");

            using var client = new HttpClient();
            var content = new StringContent(requestJson, Encoding.UTF8, "application/json");
            var response = await client.PostAsync(endpoint, content);
            var responseContent = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"Response: {responseContent}");

            var momoResp = JsonConvert.DeserializeObject<MomoPaymentResponse>(responseContent);
            if (momoResp == null)
                throw new InvalidOperationException($"MoMo trả về dữ liệu không hợp lệ: {responseContent}");

            if (momoResp.ResultCode != 0)
                throw new InvalidOperationException($"MoMo lỗi: {momoResp.Message ?? "Không có thông báo"} (ResultCode: {momoResp.ResultCode}, Phản hồi: {responseContent})");

            return momoResp;
        }

        private static string SignSHA256(string rawData, string secretKey)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(rawData));
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }
    }
}
