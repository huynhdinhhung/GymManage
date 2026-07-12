using GYM_Manage.Models.Momo;

namespace GYM_Manage.Services
{
    public interface IMomoService
    {
        Task<MomoPaymentResponse> CreatePaymentAsync(int maGoiTap);

        Task<MomoPaymentResponse> CreatePaymentAsync(string maGoiTap, decimal tongTien);

        Task<MomoPaymentResponse> CreatePaymentAsync(
            int maGoiTap,
            decimal tongTien,
            string extraData,
            string redirectUrl,
            string ipnUrl);
    }
}
