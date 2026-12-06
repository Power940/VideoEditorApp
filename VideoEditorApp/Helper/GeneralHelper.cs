using System.Globalization;

namespace VideoEditorApp.Helper
{
    public static class GeneralHelper
    {
        public static TimeSpan MapToTimeSpan(double value, double fromMin, double fromMax, TimeSpan toMin, TimeSpan toMax, bool clamp = true)
        {
            if (fromMax == fromMin) return toMin;

            double progress = (value - fromMin) / (fromMax - fromMin);

            if (clamp)
            {
                progress = Math.Clamp(progress, 0.0, 1.0);
            }

            long tickRange = toMax.Ticks - toMin.Ticks;
            return TimeSpan.FromTicks(toMin.Ticks + (long)(progress * tickRange));
        }

        public static double MapFromTimeSpan(TimeSpan value, TimeSpan fromMin, TimeSpan fromMax, double toMin, double toMax, bool clamp = true)
        {
            long tickRange = fromMax.Ticks - fromMin.Ticks;
            if (tickRange == 0) return toMin;

            double progress = (double)(value.Ticks - fromMin.Ticks) / tickRange;

            if (clamp)
            {
                progress = Math.Clamp(progress, 0.0, 1.0);
            }

            return toMin + (progress * (toMax - toMin));
        }

        public static string FloatPoint8(double value)
        {
            return value.ToString("0.########", CultureInfo.InvariantCulture);
        }
    }
}
