using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace LuckyStrikeCleanUp
{
    public partial class DebloatConfirmDialog : Window
    {
        public bool CreateRestorePoint
        {
            get { return ChkCreateRestorePoint.IsChecked == true; }
        }

        public DebloatConfirmDialog(
            string title,
            string summary,
            List<string> itemNames,
            List<string> cautionItems,
            List<string> notRecommendedItems,
            string confirmButtonText,
            bool isDestructiveAction,
            bool showRestorePointOption)
        {
            InitializeComponent();
            DwmWindowHelper.ApplyRoundedCorners(this);

            TxtHeaderTitle.Text = title;
            TxtSummary.Text = summary;
            BtnConfirm.Content = confirmButtonText;
            BtnCancelDlg.Content = AppLang.T("İptal", "Cancel");
            ChkCreateRestorePoint.Content = AppLang.T(
                "🛡️ İşlem öncesi Windows Sistem Geri Yükleme Noktası oluştur (Önerilir)",
                "🛡️ Create a Windows System Restore Point before applying (Recommended)");
            TxtRestorePointHint.Text = AppLang.T(
                "Opsiyoneldir: İsterseniz işareti kaldırıp devam edebilirsiniz. Ayrıca etkilenen tüm Kayıt Defteri (Registry) değerleri her durumda otomatik olarak yedeklenir.",
                "Optional: Uncheck to skip. All modified Registry keys are backed up automatically either way.");

            if (isDestructiveAction)
            {
                TxtHeaderIcon.Text = "🗑️";
                BtnConfirm.Background = new SolidColorBrush(Color.FromRgb(229, 57, 53));
            }

            RestorePointCard.Visibility = showRestorePointOption ? Visibility.Visible : Visibility.Collapsed;
            if (!showRestorePointOption)
            {
                ChkCreateRestorePoint.IsChecked = false;
            }

            var preview = new StringBuilder();
            if (itemNames != null)
            {
                for (int i = 0; i < itemNames.Count; i++)
                {
                    preview.Append("• ").AppendLine(itemNames[i]);
                }
            }
            TxtItemsPreview.Text = preview.ToString().TrimEnd();

            bool hasNotRec = notRecommendedItems != null && notRecommendedItems.Count > 0;
            bool hasCaution = cautionItems != null && cautionItems.Count > 0;

            if (hasNotRec || hasCaution)
            {
                WarningBanner.Visibility = Visibility.Visible;
                var warnSb = new StringBuilder();
                if (hasNotRec)
                {
                    WarningBanner.Background = new SolidColorBrush(Color.FromRgb(58, 25, 29));
                    WarningBanner.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 82, 82));
                    TxtWarningTitle.Text = AppLang.T("✕ ÖNERİLMEYEN (Sistem Kritik) Öğe Seçildi!", "✕ NOT RECOMMENDED (System Critical) Item Selected!");
                    TxtWarningTitle.Foreground = new SolidColorBrush(Color.FromRgb(255, 138, 128));
                    warnSb.AppendLine(AppLang.T("Önerilmez: ", "Not Recommended: ") + string.Join(", ", notRecommendedItems.ToArray()));
                }
                else
                {
                    WarningBanner.Background = new SolidColorBrush(Color.FromRgb(56, 42, 16));
                    WarningBanner.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 171, 0));
                    TxtWarningTitle.Text = AppLang.T("⚠️ Dikkatli Kullanılması Gereken Öğe Seçildi", "⚠️ Caution Required Item Selected");
                    TxtWarningTitle.Foreground = new SolidColorBrush(Color.FromRgb(255, 213, 79));
                }

                if (hasCaution)
                {
                    warnSb.AppendLine(AppLang.T("Dikkatli: ", "Caution: ") + string.Join(", ", cautionItems.ToArray()));
                }
                warnSb.Append(AppLang.T(
                    "Bu öğeler bazı Windows veya oyun özelliklerini etkileyebilir. Geri Yükleme Noktası oluşturmanız şiddetle tavsiye edilir.",
                    "These items may affect Windows or gaming features. Creating a System Restore Point is strongly recommended."));
                TxtWarningBody.Text = warnSb.ToString();
            }

            Loaded += (s, e) => AppSound.Play(hasNotRec || hasCaution ? AppSoundKind.Warning : AppSoundKind.Info);
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                Close();
            }
        }

        private void BtnConfirm_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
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
