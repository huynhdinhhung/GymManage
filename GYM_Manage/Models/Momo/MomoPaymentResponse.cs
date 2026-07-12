using Newtonsoft.Json;

namespace GYM_Manage.Models.Momo
{
    public class MomoPaymentResponse
    {
        [JsonProperty("payUrl")]
        public string? PayUrl { get; set; }

        [JsonProperty("message")]
        public string? Message { get; set; }

        [JsonProperty("resultCode")]
        public int ResultCode { get; set; }

        [JsonProperty("errorCode")]
        public int ErrorCode { get; set; }
    }


}
