using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ShaderPurge.Models;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;

namespace ShaderPurge.Converters
{
    public class HexToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string hex && !string.IsNullOrWhiteSpace(hex))
            {
                try
                {
                    return (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
                }
                catch
                {
                }
            }
            return MediaBrushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotImplementedException();
    }

    public class HexToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string hex && !string.IsNullOrWhiteSpace(hex))
            {
                try
                {
                    var colorObj = System.Windows.Media.ColorConverter.ConvertFromString(hex);
                    if (colorObj is MediaColor c)
                    {
                        return c;
                    }
                }
                catch
                {
                }
            }
            return MediaColor.FromRgb(96, 205, 255);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotImplementedException();
    }

    public class CategoryToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is CacheCategory category)
            {
                string hex = category switch
                {
                    CacheCategory.DirectX => "#0078D4",      // DirectX Blue
                    CacheCategory.Nvidia => "#76B900",       // NVIDIA Neon Green
                    CacheCategory.AMD => "#FF4655",          // AMD Crimson Red
                    CacheCategory.Intel => "#0071C5",        // Intel Electric Blue
                    CacheCategory.Steam => "#1A9FFF",        // Steam Azure Blue
                    CacheCategory.GameEngine => "#8E44AD",   // Engine Purple
                    _ => "#3498DB"
                };
                return (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            }
            return MediaBrushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotImplementedException();
    }

    public class CategoryToBackgroundConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is CacheCategory category)
            {
                string hex = category switch
                {
                    CacheCategory.DirectX => "#1A0078D4",
                    CacheCategory.Nvidia => "#1A76B900",
                    CacheCategory.AMD => "#1AFF4655",
                    CacheCategory.Intel => "#1A0071C5",
                    CacheCategory.Steam => "#1A1A9FFF",
                    CacheCategory.GameEngine => "#1A8E44AD",
                    _ => "#1A3498DB"
                };
                return (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            }
            return new SolidColorBrush(MediaColor.FromArgb(20, 128, 128, 128));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotImplementedException();
    }

    public class BooleanToVisibilityConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool val = value is bool b && b;
            if (Invert) val = !val;
            return val ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Visibility vis)
            {
                bool res = vis == Visibility.Visible;
                return Invert ? !res : res;
            }
            return false;
        }
    }

    public class InverseBooleanConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b) return !b;
            return false;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b) return !b;
            return false;
        }
    }

    public class StatusToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string status = value?.ToString() ?? string.Empty;
            if (status.StartsWith("Purged", StringComparison.OrdinalIgnoreCase))
            {
                return (SolidColorBrush)new BrushConverter().ConvertFromString("#2ECC71")!; // Green
            }
            if (status.StartsWith("Partially", StringComparison.OrdinalIgnoreCase))
            {
                return (SolidColorBrush)new BrushConverter().ConvertFromString("#F39C12")!; // Orange
            }
            if (status.StartsWith("Error", StringComparison.OrdinalIgnoreCase) || status.StartsWith("Scan Error", StringComparison.OrdinalIgnoreCase))
            {
                return (SolidColorBrush)new BrushConverter().ConvertFromString("#E74C3C")!; // Red
            }
            if (status.Equals("Empty", StringComparison.OrdinalIgnoreCase))
            {
                return (SolidColorBrush)new BrushConverter().ConvertFromString("#7F8C8D")!; // Gray
            }
            if (status.Equals("Ready to Purge", StringComparison.OrdinalIgnoreCase))
            {
                return (SolidColorBrush)new BrushConverter().ConvertFromString("#3498DB")!; // Blue
            }
            return (SolidColorBrush)new BrushConverter().ConvertFromString("#BDC3C7")!;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotImplementedException();
    }
}
