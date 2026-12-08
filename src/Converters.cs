using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    internal static class FrozenBrushes
    {
        public static SolidColorBrush Create(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public static SolidColorBrush Create(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }
    }

    public class StatusToBrushConverter : IValueConverter
    {
        private static readonly SolidColorBrush Pending = FrozenBrushes.Create(148, 163, 184);
        private static readonly SolidColorBrush Running = FrozenBrushes.Create(0, 210, 255);
        private static readonly SolidColorBrush Completed = FrozenBrushes.Create(0, 230, 118);
        private static readonly SolidColorBrush Warning = FrozenBrushes.Create(255, 171, 0);
        private static readonly SolidColorBrush Error = FrozenBrushes.Create(255, 82, 82);
        private static readonly SolidColorBrush Skipped = FrozenBrushes.Create(100, 110, 130);
        private static readonly SolidColorBrush Idle = FrozenBrushes.Create(160, 170, 190);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is StepStatus)
            {
                switch ((StepStatus)value)
                {
                    case StepStatus.Pending: return Pending;
                    case StepStatus.Running: return Running;
                    case StepStatus.Completed: return Completed;
                    case StepStatus.Warning: return Warning;
                    case StepStatus.Error: return Error;
                    case StepStatus.Skipped: return Skipped;
                    default: return Idle;
                }
            }
            return Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class StatusToBadgeBgConverter : IValueConverter
    {
        private static readonly SolidColorBrush Pending = FrozenBrushes.Create(30, 148, 163, 184);
        private static readonly SolidColorBrush Running = FrozenBrushes.Create(40, 0, 210, 255);
        private static readonly SolidColorBrush Completed = FrozenBrushes.Create(40, 0, 230, 118);
        private static readonly SolidColorBrush Warning = FrozenBrushes.Create(40, 255, 171, 0);
        private static readonly SolidColorBrush Error = FrozenBrushes.Create(40, 255, 82, 82);
        private static readonly SolidColorBrush Skipped = FrozenBrushes.Create(30, 100, 110, 130);
        private static readonly SolidColorBrush Idle = FrozenBrushes.Create(25, 255, 255, 255);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is StepStatus)
            {
                switch ((StepStatus)value)
                {
                    case StepStatus.Pending: return Pending;
                    case StepStatus.Running: return Running;
                    case StepStatus.Completed: return Completed;
                    case StepStatus.Warning: return Warning;
                    case StepStatus.Error: return Error;
                    case StepStatus.Skipped: return Skipped;
                    default: return Idle;
                }
            }
            return Brushes.Transparent;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class StatusToIconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is StepStatus)
            {
                switch ((StepStatus)value)
                {
                    case StepStatus.Pending: return "◷";
                    case StepStatus.Running: return "⚡";
                    case StepStatus.Completed: return "✓";
                    case StepStatus.Warning: return "⚠";
                    case StepStatus.Error: return "✕";
                    case StepStatus.Skipped: return "⊘";
                    default: return "○";
                }
            }
            return "○";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class StatusToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is StepStatus && ((StepStatus)value) != StepStatus.Idle)
                return Visibility.Visible;
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class StepRecToBrushConverter : IValueConverter
    {
        private static readonly SolidColorBrush Recommended = FrozenBrushes.Create(52, 211, 153);
        private static readonly SolidColorBrush Optional = FrozenBrushes.Create(148, 163, 184);
        private static readonly SolidColorBrush Caution = FrozenBrushes.Create(251, 191, 36);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is StepRecommendation)
            {
                switch ((StepRecommendation)value)
                {
                    case StepRecommendation.Recommended: return Recommended;
                    case StepRecommendation.Caution: return Caution;
                    default: return Optional;
                }
            }
            return Optional;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class StepRecToBgConverter : IValueConverter
    {
        private static readonly SolidColorBrush Recommended = FrozenBrushes.Create(28, 16, 185, 129);
        private static readonly SolidColorBrush Optional = FrozenBrushes.Create(28, 148, 163, 184);
        private static readonly SolidColorBrush Caution = FrozenBrushes.Create(30, 245, 158, 11);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is StepRecommendation)
            {
                switch ((StepRecommendation)value)
                {
                    case StepRecommendation.Recommended: return Recommended;
                    case StepRecommendation.Caution: return Caution;
                    default: return Optional;
                }
            }
            return Optional;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class RemnantCategoryToBrushConverter : IValueConverter
    {
        private static readonly SolidColorBrush Cache = FrozenBrushes.Create(0, 210, 255);
        private static readonly SolidColorBrush Document = FrozenBrushes.Create(255, 171, 0);
        private static readonly SolidColorBrush Registry = FrozenBrushes.Create(186, 104, 200);
        private static readonly SolidColorBrush Folder = FrozenBrushes.Create(0, 230, 118);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is RemnantCategory)
            {
                switch ((RemnantCategory)value)
                {
                    case RemnantCategory.Cache: return Cache;
                    case RemnantCategory.Document: return Document;
                    case RemnantCategory.Registry: return Registry;
                    default: return Folder;
                }
            }
            return Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class RemnantCategoryToBgConverter : IValueConverter
    {
        private static readonly SolidColorBrush Cache = FrozenBrushes.Create(40, 0, 210, 255);
        private static readonly SolidColorBrush Document = FrozenBrushes.Create(45, 255, 171, 0);
        private static readonly SolidColorBrush Registry = FrozenBrushes.Create(45, 186, 104, 200);
        private static readonly SolidColorBrush Folder = FrozenBrushes.Create(40, 0, 230, 118);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is RemnantCategory)
            {
                switch ((RemnantCategory)value)
                {
                    case RemnantCategory.Cache: return Cache;
                    case RemnantCategory.Document: return Document;
                    case RemnantCategory.Registry: return Registry;
                    default: return Folder;
                }
            }
            return Brushes.Transparent;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool flag = (value is bool) && (bool)value;
            return flag ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class IsFolderCategoryToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is RemnantCategory)
            {
                return ((RemnantCategory)value) != RemnantCategory.Registry
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class InverseBoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool flag = (value is bool) && (bool)value;
            return flag ? Visibility.Collapsed : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class RiskLevelToBrushConverter : IValueConverter
    {
        private static readonly SolidColorBrush Recommended = FrozenBrushes.Create(0, 230, 118);
        private static readonly SolidColorBrush Optional = FrozenBrushes.Create(0, 210, 255);
        private static readonly SolidColorBrush Caution = FrozenBrushes.Create(255, 171, 0);
        private static readonly SolidColorBrush NotRecommended = FrozenBrushes.Create(255, 82, 82);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is DebloatRiskLevel)
            {
                switch ((DebloatRiskLevel)value)
                {
                    case DebloatRiskLevel.Recommended: return Recommended;
                    case DebloatRiskLevel.Optional: return Optional;
                    case DebloatRiskLevel.Caution: return Caution;
                    case DebloatRiskLevel.NotRecommended: return NotRecommended;
                }
            }
            return Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class RiskLevelToBgConverter : IValueConverter
    {
        private static readonly SolidColorBrush Recommended = FrozenBrushes.Create(38, 0, 230, 118);
        private static readonly SolidColorBrush Optional = FrozenBrushes.Create(38, 0, 210, 255);
        private static readonly SolidColorBrush Caution = FrozenBrushes.Create(42, 255, 171, 0);
        private static readonly SolidColorBrush NotRecommended = FrozenBrushes.Create(45, 255, 82, 82);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is DebloatRiskLevel)
            {
                switch ((DebloatRiskLevel)value)
                {
                    case DebloatRiskLevel.Recommended: return Recommended;
                    case DebloatRiskLevel.Optional: return Optional;
                    case DebloatRiskLevel.Caution: return Caution;
                    case DebloatRiskLevel.NotRecommended: return NotRecommended;
                }
            }
            return Brushes.Transparent;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class ApplyStateToDotBrushConverter : IValueConverter
    {
        private static readonly SolidColorBrush GreenDot = FrozenBrushes.Create(0, 230, 118);
        private static readonly SolidColorBrush YellowDot = FrozenBrushes.Create(255, 193, 7);
        private static readonly SolidColorBrush RedDot = FrozenBrushes.Create(239, 83, 80);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is DebloatApplyState)
            {
                switch ((DebloatApplyState)value)
                {
                    case DebloatApplyState.Applied: return GreenDot;
                    case DebloatApplyState.Partial: return YellowDot;
                    default: return RedDot;
                }
            }
            return Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class AppInstallStateToDotBrushConverter : IValueConverter
    {
        private static readonly SolidColorBrush GreenDot = FrozenBrushes.Create(0, 230, 118);
        private static readonly SolidColorBrush YellowDot = FrozenBrushes.Create(255, 193, 7);
        private static readonly SolidColorBrush RedDot = FrozenBrushes.Create(239, 83, 80);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is AppInstallState)
            {
                switch ((AppInstallState)value)
                {
                    case AppInstallState.Installed: return GreenDot;
                    case AppInstallState.Partial: return YellowDot;
                    default: return RedDot;
                }
            }
            return Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
