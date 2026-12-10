using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    public enum AppDialogTone
    {
        Info,
        Success,
        Warning,
        Error,
        Question
    }

    public partial class AppDialog : Window
    {
        private readonly bool _isConfirm;

        public AppDialog(string title, string message, AppDialogTone tone, bool isConfirm, string okText, string cancelText, string detailText)
        {
            InitializeComponent();
            DwmWindowHelper.ApplyRoundedCorners(this);
            _isConfirm = isConfirm;

            TxtTitle.Text = title ?? "CoreCare";
            TxtMessage.Text = message ?? "";
            BtnOk.Content = string.IsNullOrEmpty(okText)
                ? (isConfirm ? AppLang.T("Onayla", "Confirm") : AppLang.T("Tamam", "OK"))
                : okText;

            if (isConfirm)
            {
                BtnCancel.Visibility = Visibility.Visible;
                BtnCancel.Content = string.IsNullOrEmpty(cancelText) ? AppLang.T("İptal", "Cancel") : cancelText;
            }

            if (!string.IsNullOrWhiteSpace(detailText))
            {
                DetailBox.Visibility = Visibility.Visible;
                TxtDetail.Text = detailText;
            }

            ApplyTone(tone);
            Loaded += (s, e) => PlayToneSound(tone);
        }

        private void ApplyTone(AppDialogTone tone)
        {
            switch (tone)
            {
                case AppDialogTone.Success:
                    TxtIcon.Text = "✓";
                    TxtIcon.Foreground = new SolidColorBrush(Color.FromRgb(0, 230, 118));
                    IconCircle.Background = new SolidColorBrush(Color.FromArgb(45, 0, 230, 118));
                    RootBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(32, 95, 70));
                    BtnOk.Background = new SolidColorBrush(Color.FromRgb(0, 168, 107));
                    break;
                case AppDialogTone.Warning:
                    TxtIcon.Text = "!";
                    TxtIcon.Foreground = new SolidColorBrush(Color.FromRgb(255, 171, 0));
                    IconCircle.Background = new SolidColorBrush(Color.FromArgb(48, 255, 171, 0));
                    RootBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(120, 88, 28));
                    BtnOk.Background = new SolidColorBrush(Color.FromRgb(217, 119, 6));
                    break;
                case AppDialogTone.Error:
                    TxtIcon.Text = "✕";
                    TxtIcon.Foreground = new SolidColorBrush(Color.FromRgb(255, 82, 82));
                    IconCircle.Background = new SolidColorBrush(Color.FromArgb(48, 255, 82, 82));
                    RootBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(125, 42, 48));
                    BtnOk.Background = new SolidColorBrush(Color.FromRgb(220, 53, 69));
                    break;
                case AppDialogTone.Question:
                    TxtIcon.Text = "?";
                    TxtIcon.Foreground = new SolidColorBrush(Color.FromRgb(0, 210, 255));
                    IconCircle.Background = new SolidColorBrush(Color.FromArgb(45, 0, 210, 255));
                    RootBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(46, 68, 102));
                    BtnOk.Background = new SolidColorBrush(Color.FromRgb(0, 180, 216));
                    break;
                default:
                    TxtIcon.Text = "i";
                    TxtIcon.Foreground = new SolidColorBrush(Color.FromRgb(0, 210, 255));
                    IconCircle.Background = new SolidColorBrush(Color.FromArgb(45, 0, 210, 255));
                    RootBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(46, 56, 88));
                    BtnOk.Background = new SolidColorBrush(Color.FromRgb(0, 180, 216));
                    break;
            }
        }

        private static void PlayToneSound(AppDialogTone tone)
        {
            switch (tone)
            {
                case AppDialogTone.Success: AppSound.Play(AppSoundKind.Success); break;
                case AppDialogTone.Warning: AppSound.Play(AppSoundKind.Warning); break;
                case AppDialogTone.Error: AppSound.Play(AppSoundKind.Error); break;
                default: AppSound.Play(AppSoundKind.Info); break;
            }
        }

        public static void ShowInfo(Window owner, string title, string message, string detail = null)
        {
            ShowInternal(owner, title, message, AppDialogTone.Info, false, AppLang.T("Tamam", "OK"), null, detail);
        }

        public static void ShowSuccess(Window owner, string title, string message, string detail = null)
        {
            ShowInternal(owner, title, message, AppDialogTone.Success, false, AppLang.T("Tamam", "OK"), null, detail);
        }

        public static void ShowWarning(Window owner, string title, string message, string detail = null)
        {
            ShowInternal(owner, title, message, AppDialogTone.Warning, false, AppLang.T("Tamam", "OK"), null, detail);
        }

        public static void ShowError(Window owner, string title, string message, string detail = null)
        {
            ShowInternal(owner, title, message, AppDialogTone.Error, false, AppLang.T("Tamam", "OK"), null, detail);
        }

        public static bool Confirm(Window owner, string title, string message, string okText = null, string cancelText = null, AppDialogTone tone = AppDialogTone.Question, string detail = null)
        {
            return ShowInternal(owner, title, message, tone, true,
                string.IsNullOrEmpty(okText) ? AppLang.T("Evet", "Yes") : okText,
                string.IsNullOrEmpty(cancelText) ? AppLang.T("İptal", "Cancel") : cancelText,
                detail);
        }

        private static bool ShowInternal(Window owner, string title, string message, AppDialogTone tone, bool isConfirm, string okText, string cancelText, string detail)
        {
            var dlg = new AppDialog(title, message, tone, isConfirm, okText, cancelText, detail);
            if (owner != null && owner.IsLoaded)
            {
                dlg.Owner = owner;
            }
            else
            {
                dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            return dlg.ShowDialog() == true;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                Close();
            }
            else if (e.Key == Key.Enter && !_isConfirm)
            {
                DialogResult = true;
                Close();
            }
        }

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.LeftButton == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }
    }
}
