namespace WedNightFury.Services
{
    public class MoMoSettings
    {
        public string PartnerCode { get; set; } = "";
        public string AccessKey { get; set; } = "";
        public string SecretKey { get; set; } = "";

        /// <summary>VD: https://test-payment.momo.vn/v2/gateway/api/create</summary>
        public string Endpoint { get; set; } = "";

        /// <summary>VD: http://localhost:5000/Order/MomoReturn</summary>
        public string ReturnUrl { get; set; } = "";

        /// <summary>VD: http://localhost:5000/Order/MomoNotify</summary>
        public string NotifyUrl { get; set; } = "";

        public bool IsDemo { get; set; } = true;
    }
}
