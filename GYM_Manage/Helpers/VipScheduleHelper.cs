using GYM_Manage.Data;
using GYM_Manage.Models;
using Microsoft.EntityFrameworkCore;

namespace GYM_Manage.Helpers
{
    public static class VipScheduleHelper
    {
        public static async Task<bool> CreateVipScheduleAsync(
            GYM_DBcontext context,
            DangKyGoiTap dk,
            DateTime ngayBatDau,
            DateTime ngayKetThuc)
        {
            if (dk.MaHuanLuyenVien == null || dk.ThuTrongTuan == null || dk.MaCa == null)
                return false;

            var lichLam = await context.LichLamViecHLVs.AnyAsync(x =>
                x.MaHuanLuyenVien == dk.MaHuanLuyenVien &&
                x.ThuTrongTuan == dk.ThuTrongTuan &&
                x.MaCa == dk.MaCa);

            if (!lichLam)
                return false;

            var firstDate = LichTapHelper.GetNextTrainingDate(dk.ThuTrongTuan.Value, ngayBatDau);
            dk.NgayTap = firstDate;

            foreach (var ngayTap in LichTapHelper.GetTrainingDatesInRange(
                         dk.ThuTrongTuan.Value,
                         ngayBatDau,
                         ngayKetThuc))
            {
                context.LichTapThanhViens.Add(new LichTapThanhVien
                {
                    MaDangKy = dk.MaDangKy,
                    MaThanhVien = dk.MaThanhVien,
                    MaHuanLuyenVien = dk.MaHuanLuyenVien.Value,
                    MaCa = dk.MaCa.Value,
                    NgayTap = ngayTap,
                    IsHLVThayThe = false
                });
            }

            return true;
        }
    }
}
