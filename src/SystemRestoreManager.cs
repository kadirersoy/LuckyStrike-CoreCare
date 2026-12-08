using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace LuckyStrikeCleanUp
{
    public class SystemRestorePointItem
    {
        public uint SequenceNumber { get; set; }
        public string Description { get; set; }
        public DateTime CreationTime { get; set; }
        public uint RestorePointType { get; set; }

        public string SequenceBadge
        {
            get { return "#" + SequenceNumber; }
        }

        public string CreationTimeFormatted
        {
            get
            {
                if (CreationTime == DateTime.MinValue) return "-";
                return CreationTime.ToString("dd.MM.yyyy HH:mm");
            }
        }

        public string TypeBadgeText
        {
            get
            {
                switch (RestorePointType)
                {
                    case 0: return AppLang.T("Kurulum", "App Install");
                    case 1: return AppLang.T("Kaldırma", "App Uninstall");
                    case 10: return AppLang.T("Sürücü", "Device Driver");
                    case 12: return AppLang.T("Ayar Değişikliği", "Modify Settings");
                    case 16: return AppLang.T("Windows Güncelleme", "Windows Update");
                    default: return AppLang.T("Manuel / Sistem", "Manual / System");
                }
            }
        }

        public string RestoreButtonText
        {
            get { return AppLang.T("⏪ Geri Yükle", "⏪ Restore"); }
        }

        public string DeleteButtonText
        {
            get { return AppLang.T("🗑️ Sil", "🗑️ Delete"); }
        }

        public string RestoreTooltip
        {
            get
            {
                return AppLang.T(
                    "Sistemi bu geri yükleme noktasına döndürür (bilgisayar yeniden başlatılır)",
                    "Restore Windows to this restore point (PC will restart)");
            }
        }

        public string DeleteTooltip
        {
            get
            {
                return AppLang.T(
                    "Bu geri yükleme noktasını diskten kalıcı olarak siler",
                    "Delete this restore point permanently");
            }
        }
    }

    public class RestorePointQueryResult
    {
        public bool Success { get; set; }
        public bool RequiresAdmin { get; set; }
        public string ErrorMessage { get; set; }
        public List<SystemRestorePointItem> Points { get; set; }

        public RestorePointQueryResult()
        {
            Points = new List<SystemRestorePointItem>();
        }
    }

    public class SystemRestoreOpResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public uint ErrorCode { get; set; }
    }

    public static class SystemRestoreManager
    {
        [DllImport("srclient.dll", SetLastError = true)]
        private static extern uint SRRemoveRestorePoint(uint dwRPNum);

        public static async Task<RestorePointQueryResult> LoadRestorePointsAsync()
        {
            return await Task.Run(() =>
            {
                var result = new RestorePointQueryResult();
                if (!CleanUpEngine.IsAdministrator())
                {
                    result.RequiresAdmin = true;
                    result.ErrorMessage = AppLang.T(
                        "Sistem Geri Yükleme Noktalarını listelemek için Yönetici yetkisi gerekir.",
                        "Administrator privileges are required to list System Restore Points.");
                    return result;
                }

                try
                {
                    var scope = new ManagementScope(@"\\.\root\default");
                    scope.Connect();
                    var query = new ObjectQuery("SELECT SequenceNumber, Description, CreationTime, RestorePointType FROM SystemRestore");
                    using (var searcher = new ManagementObjectSearcher(scope, query))
                    using (var results = searcher.Get())
                    {
                        foreach (ManagementObject obj in results)
                        {
                            try
                            {
                                uint seq = obj["SequenceNumber"] != null ? Convert.ToUInt32(obj["SequenceNumber"]) : 0;
                                string desc = obj["Description"] != null ? obj["Description"].ToString().Trim() : "";
                                uint rpType = obj["RestorePointType"] != null ? Convert.ToUInt32(obj["RestorePointType"]) : 12;

                                DateTime dt = DateTime.MinValue;
                                string rawTime = obj["CreationTime"] != null ? obj["CreationTime"].ToString() : "";
                                if (!string.IsNullOrWhiteSpace(rawTime))
                                {
                                    try { dt = ManagementDateTimeConverter.ToDateTime(rawTime).ToLocalTime(); }
                                    catch
                                    {
                                        DateTime parsed;
                                        if (DateTime.TryParse(rawTime, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out parsed))
                                            dt = parsed.ToLocalTime();
                                    }
                                }

                                result.Points.Add(new SystemRestorePointItem
                                {
                                    SequenceNumber = seq,
                                    Description = string.IsNullOrWhiteSpace(desc) ? AppLang.T("Sistem Geri Yükleme Noktası", "System Restore Point") : desc,
                                    CreationTime = dt,
                                    RestorePointType = rpType
                                });
                            }
                            catch { }
                        }
                    }

                    result.Points.Sort(delegate(SystemRestorePointItem a, SystemRestorePointItem b)
                    {
                        int c = b.SequenceNumber.CompareTo(a.SequenceNumber);
                        return c != 0 ? c : b.CreationTime.CompareTo(a.CreationTime);
                    });

                    result.Success = true;
                }
                catch (UnauthorizedAccessException)
                {
                    result.RequiresAdmin = true;
                    result.ErrorMessage = AppLang.T(
                        "WMI Sistem Geri Yükleme erişimi için Yönetici yetkisi gerekir.",
                        "Administrator access is required to query System Restore.");
                }
                catch (Exception ex)
                {
                    result.Success = false;
                    result.ErrorMessage = ex.Message;
                }
                return result;
            });
        }

        public static async Task<SystemRestoreOpResult> CreateRestorePointAsync(string description)
        {
            string desc = string.IsNullOrWhiteSpace(description)
                ? AppLang.T("CoreCare Bakım Noktası", "CoreCare Maintenance Point")
                : description.Trim();
            if (desc.Length > 64) desc = desc.Substring(0, 64);

            return await Task.Run(() =>
            {
                if (!CleanUpEngine.IsAdministrator())
                {
                    return new SystemRestoreOpResult
                    {
                        Success = false,
                        Message = AppLang.T(
                            "Geri Yükleme Noktası oluşturmak için Yönetici yetkisi gerekir.",
                            "Administrator privileges are required to create a Restore Point.")
                    };
                }

                try
                {
                    using (var mc = new ManagementClass(new ManagementScope(@"\\.\root\default"), new ManagementPath("SystemRestore"), new ObjectGetOptions()))
                    {
                        ManagementBaseObject inParams = mc.GetMethodParameters("CreateRestorePoint");
                        inParams["Description"] = desc;
                        inParams["RestorePointType"] = 12; // MODIFY_SETTINGS
                        inParams["EventType"] = 100;        // BEGIN_SYSTEM_CHANGE

                        ManagementBaseObject outParams = mc.InvokeMethod("CreateRestorePoint", inParams, null);
                        uint code = outParams != null && outParams["ReturnValue"] != null
                            ? Convert.ToUInt32(outParams["ReturnValue"])
                            : 1;

                        if (code == 0)
                        {
                            return new SystemRestoreOpResult
                            {
                                Success = true,
                                ErrorCode = 0,
                                Message = string.Format(AppLang.T("Geri yükleme noktası oluşturuldu: {0}", "Restore point created: {0}"), desc)
                            };
                        }
                    }
                }
                catch { }

                // Fallback: PowerShell Checkpoint-Computer (handles frequency limit bypass if any or reports reason cleanly)
                try
                {
                    string safeDesc = desc.Replace("'", "''");
                    var psi = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = string.Format("-NoProfile -ExecutionPolicy Bypass -Command \"Checkpoint-Computer -Description '{0}' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop\"", safeDesc),
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        RedirectStandardError = true,
                        RedirectStandardOutput = true
                    };
                    using (var p = Process.Start(psi))
                    {
                        if (p != null)
                        {
                            string stderr = p.StandardError.ReadToEnd();
                            p.WaitForExit(35000);
                            if (p.ExitCode == 0)
                            {
                                return new SystemRestoreOpResult
                                {
                                    Success = true,
                                    ErrorCode = 0,
                                    Message = string.Format(AppLang.T("Geri yükleme noktası oluşturuldu: {0}", "Restore point created: {0}"), desc)
                                };
                            }
                            return new SystemRestoreOpResult
                            {
                                Success = false,
                                ErrorCode = (uint)p.ExitCode,
                                Message = !string.IsNullOrWhiteSpace(stderr)
                                    ? stderr.Trim()
                                    : AppLang.T(
                                        "Oluşturulamadı. Windows Sistem Koruması kapalı olabilir veya son 24 saat içinde zaten bir nokta oluşturulmuş olabilir.",
                                        "Creation failed. Windows System Protection may be disabled or a point was already created within the last 24 hours.")
                            };
                        }
                    }
                }
                catch (Exception ex)
                {
                    return new SystemRestoreOpResult { Success = false, Message = ex.Message };
                }

                return new SystemRestoreOpResult
                {
                    Success = false,
                    Message = AppLang.T(
                        "Sistem Geri Yükleme Noktası oluşturulamadı. Sistem Korumasının açık olduğundan emin olun.",
                        "Could not create Restore Point. Ensure Windows System Protection is enabled.")
                };
            });
        }

        public static async Task<SystemRestoreOpResult> DeleteRestorePointAsync(uint sequenceNumber)
        {
            return await Task.Run(() =>
            {
                if (!CleanUpEngine.IsAdministrator())
                {
                    return new SystemRestoreOpResult
                    {
                        Success = false,
                        Message = AppLang.T(
                            "Geri Yükleme Noktası silmek için Yönetici yetkisi gerekir.",
                            "Administrator privileges are required to delete a Restore Point.")
                    };
                }

                try
                {
                    uint res = SRRemoveRestorePoint(sequenceNumber);
                    if (res == 0)
                    {
                        return new SystemRestoreOpResult
                        {
                            Success = true,
                            ErrorCode = 0,
                            Message = string.Format(AppLang.T("#{0} geri yükleme noktası silindi.", "Restore point #{0} deleted."), sequenceNumber)
                        };
                    }
                    return new SystemRestoreOpResult
                    {
                        Success = false,
                        ErrorCode = res,
                        Message = string.Format(AppLang.T("Silinemedi (Win32 Hata Kodu: {0}).", "Could not delete (Win32 Error Code: {0})."), res)
                    };
                }
                catch (Exception ex)
                {
                    return new SystemRestoreOpResult { Success = false, Message = ex.Message };
                }
            });
        }

        public static async Task<SystemRestoreOpResult> StartRestoreAsync(uint sequenceNumber)
        {
            return await Task.Run(() =>
            {
                if (!CleanUpEngine.IsAdministrator())
                {
                    return new SystemRestoreOpResult
                    {
                        Success = false,
                        Message = AppLang.T(
                            "Sistemi geri yüklemek için Yönetici yetkisi gerekir.",
                            "Administrator privileges are required to start System Restore.")
                    };
                }

                try
                {
                    using (var mc = new ManagementClass(new ManagementScope(@"\\.\root\default"), new ManagementPath("SystemRestore"), new ObjectGetOptions()))
                    {
                        ManagementBaseObject inParams = mc.GetMethodParameters("Restore");
                        inParams["SequenceNumber"] = sequenceNumber;
                        ManagementBaseObject outParams = mc.InvokeMethod("Restore", inParams, null);
                        uint code = outParams != null && outParams["ReturnValue"] != null
                            ? Convert.ToUInt32(outParams["ReturnValue"])
                            : 1;

                        if (code == 0)
                        {
                            return new SystemRestoreOpResult
                            {
                                Success = true,
                                ErrorCode = 0,
                                Message = string.Format(
                                    AppLang.T("#{0} noktasına geri yükleme kuyruğa alındı. Bilgisayar yeniden başlatılıyor...",
                                              "System Restore to #{0} queued. Restarting computer..."),
                                    sequenceNumber)
                            };
                        }

                        return new SystemRestoreOpResult
                        {
                            Success = false,
                            ErrorCode = code,
                            Message = string.Format(
                                AppLang.T("Geri yükleme başlatılamadı (WMI Kod: {0}).", "Failed to queue restore (WMI Code: {0})."),
                                code)
                        };
                    }
                }
                catch (Exception ex)
                {
                    return new SystemRestoreOpResult { Success = false, Message = ex.Message };
                }
            });
        }
    }
}
