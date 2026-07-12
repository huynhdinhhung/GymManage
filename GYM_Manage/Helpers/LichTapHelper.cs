namespace GYM_Manage.Helpers
{
    public static class LichTapHelper
    {
        /// <summary>
        /// thuTrongTuan: 1 = Thứ 2, ..., 7 = Chủ nhật
        /// </summary>
        public static string GetThuText(int thu) => thu switch
        {
            1 => "Thứ 2",
            2 => "Thứ 3",
            3 => "Thứ 4",
            4 => "Thứ 5",
            5 => "Thứ 6",
            6 => "Thứ 7",
            7 => "Chủ nhật",
            _ => "Không rõ"
        };

        public static DateTime GetNextTrainingDate(int thuTrongTuan, DateTime? fromDate = null)
        {
            var start = (fromDate ?? DateTime.Today).Date;

            int currentThu = (int)start.DayOfWeek;
            if (currentThu == 0)
                currentThu = 7;

            int daysUntil = thuTrongTuan - currentThu;
            if (daysUntil < 0)
                daysUntil += 7;

            return start.AddDays(daysUntil);
        }

        public static IEnumerable<DateTime> GetTrainingDatesInRange(
            int thuTrongTuan,
            DateTime ngayBatDau,
            DateTime ngayKetThuc)
        {
            var first = GetNextTrainingDate(thuTrongTuan, ngayBatDau);

            for (var date = first.Date; date <= ngayKetThuc.Date; date = date.AddDays(7))
                yield return date;
        }
    }
}
