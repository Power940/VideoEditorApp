using System.Globalization;

namespace VideoEditorApp.Converters
{
    public class AspectRatioHeightConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is double parentWidth && parentWidth > 0)
            {
                return parentWidth * 0.28125;
            }
            return 0;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}