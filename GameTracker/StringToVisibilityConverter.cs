using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using System;

namespace GameTracker
{
    /// <summary>
    /// Shows an element when the bound string has content, and hides it otherwise.
    /// </summary>
    public class StringToVisibilityConverter : IValueConverter
    {
        public object Convert(
            object value,
            Type targetType,
            object parameter,
            string language)
        {
            return value is string text && !string.IsNullOrWhiteSpace(text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        public object ConvertBack(
            object value,
            Type targetType,
            object parameter,
            string language)
        {
            throw new NotImplementedException();
        }
    }
}
