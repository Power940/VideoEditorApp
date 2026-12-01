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
    }
}
