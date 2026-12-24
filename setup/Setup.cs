// Установщик просмотрщика изображений «Кадр».
// Компилируется компилятором C# 5 из состава .NET Framework 4.8 (см. build-setup.ps1).
// Внутрь exe встроен Kadr.exe (ресурс KadrPayload.exe). Установка выполняется в профиль
// пользователя (%LOCALAPPDATA%\Programs\Kadr) и не требует прав администратора.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Кадр — установка")]
[assembly: AssemblyDescription("Установщик бесплатного просмотрщика изображений «Кадр».")]
[assembly: AssemblyCompany("Кадр")]
[assembly: AssemblyProduct("Кадр")]
[assembly: AssemblyCopyright("© 2026 Кадр. Лицензия MIT.")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace KadrSetup
{
    // ── Общие сведения ───────────────────────────────────────────────────────

    internal static class AppInfo
    {
        public const string ProgId = "Kadr.Image";
        public const string PayloadResource = "KadrPayload.exe";
        public const string DisplayName = "Кадр — просмотр изображений";
        public const string Version = "1.1";

        public static readonly string[] Extensions = new string[]
        {
            ".jpg", ".jpeg", ".jpe", ".jfif",
            ".png", ".apng", ".gif",
            ".bmp", ".dib", ".tif", ".tiff", ".ico",
            ".webp", ".avif", ".heic", ".heif",
            ".jxr", ".wdp", ".hdp"
        };

        public static string LocalAppData { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        public static string RoamingAppData { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        public static string InstallDir { get { return Path.Combine(LocalAppData, @"Programs\Kadr"); } }
        public static string TargetExe { get { return Path.Combine(InstallDir, "Kadr.exe"); } }
        public static string UninstallerExe { get { return Path.Combine(InstallDir, "uninstall.exe"); } }
        public static string SettingsDir { get { return Path.Combine(RoamingAppData, "Kadr"); } }
        public static string StartMenuLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Кадр.lnk"); } }
        public static string DesktopLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Кадр.lnk"); } }
    }

    internal sealed class InstallOptions
    {
        public bool MakeDefault;
        public bool DesktopShortcut;
        public bool Launch;
    }

    internal delegate void ReportProgress(int percent, string text);

    // ── Вызовы Win32 ─────────────────────────────────────────────────────────

    internal static class NativeMethods
    {
        public const int HKEY_CURRENT_USER = unchecked((int)0x80000001);

        [DllImport("shell32.dll")]
        public static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        public static extern int RegOpenKeyEx(IntPtr hKey, string subKey, int options, int samDesired, out IntPtr hkResult);

        [DllImport("advapi32.dll")]
        public static extern int RegQueryInfoKey(IntPtr hKey, IntPtr lpClass, IntPtr lpcchClass, IntPtr lpReserved,
            IntPtr lpcSubKeys, IntPtr lpcbMaxSubKeyLen, IntPtr lpcbMaxClassLen, IntPtr lpcValues,
            IntPtr lpcbMaxValueNameLen, IntPtr lpcbMaxValueLen, IntPtr lpcbSecurityDescriptor, out long lpftLastWriteTime);

        [DllImport("advapi32.dll")]
        public static extern int RegCloseKey(IntPtr hKey);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        public static extern int RegDeleteTree(IntPtr hKey, string subKey);
    }

    // ── Хеш UserChoice (классический алгоритм Windows 10/11) ──────────────────

    internal static class AssocHash
    {
        private const string Experience = "user choice set via windows user experience {d18b6dd5-6124-4341-9318-804003bafa0b}";

        private static uint WordSwap(uint v) { return (v >> 16) | (v << 16); }

        public static long GetKeyLastWriteTime(string subKey)
        {
            IntPtr h;
            int rc = NativeMethods.RegOpenKeyEx(new IntPtr(NativeMethods.HKEY_CURRENT_USER), subKey, 0, 0x20019, out h);
            if (rc != 0) return 0;
            try
            {
                long ft;
                rc = NativeMethods.RegQueryInfoKey(h, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out ft);
                if (rc != 0) return 0;
                return ft;
            }
            finally
            {
                NativeMethods.RegCloseKey(h);
            }
        }

        public static string Compute(string ext, string sid, string progId, long rawFileTime)
        {
            long clamped = rawFileTime - (rawFileTime % 600000000L);
            string stamp = clamped.ToString("x16");
            string text = (ext + sid + progId).ToLowerInvariant() + stamp + Experience + "\0";
            byte[] data = Encoding.Unicode.GetBytes(text);
            byte[] md5;
            using (MD5 md = MD5.Create())
            {
                md5 = md.ComputeHash(data);
            }
            byte[] a = Part1(data, md5);
            byte[] b = Part2(data, md5);
            byte[] result = new byte[8];
            for (int i = 0; i < 8; i++) result[i] = (byte)(a[i] ^ b[i]);
            return Convert.ToBase64String(result);
        }

        private static byte[] Part1(byte[] data, byte[] hashedData)
        {
            byte[] result = new byte[8];
            unchecked
            {
                uint length = (uint)((((data.Length >> 2) & 1) < 1 ? 1 : 0) + (data.Length >> 2) - 1);
                uint[] dwordData = new uint[length];
                uint[] dwordMd5 = new uint[4];
                for (int i = 0; i < dwordData.Length; i++) dwordData[i] = BitConverter.ToUInt32(data, i * 4);
                dwordMd5[0] = BitConverter.ToUInt32(hashedData, 0);
                dwordMd5[1] = BitConverter.ToUInt32(hashedData, 4);
                dwordMd5[2] = BitConverter.ToUInt32(hashedData, 8);
                dwordMd5[3] = BitConverter.ToUInt32(hashedData, 12);
                if (length <= 1 || (length & 1) == 1) return result;

                uint v5 = 0, v6 = 0;
                uint v7 = (length - 2) >> 1;
                uint v18 = v7++;
                uint v8 = v7;
                uint v19 = v7;
                uint res = 0;
                uint v9 = (dwordMd5[1] | 1) + 0x13DB0000u;
                uint v10 = (dwordMd5[0] | 1) + 0x69FB0000u;
                do
                {
                    uint v11 = dwordData[v6] + res;
                    v6 += 2;
                    uint v12 = 0x79F8A395u * (v10 * v11 - 0x10FA9605u * (v11 >> 16)) + 0x689B6B9Fu * ((v10 * v11 - 0x10FA9605u * (v11 >> 16)) >> 16);
                    uint v13 = 0xEA970001u * v12 - 0x3C101569u * (v12 >> 16);
                    uint v14 = v13 + v5;
                    uint v15 = v9 * (dwordData[v6 - 1] + v13) - 0x3CE8EC25u * ((dwordData[v6 - 1] + v13) >> 16);
                    res = 0x1EC90001u * (0x59C3AF2Du * v15 - 0x2232E0F1u * (v15 >> 16)) + 0x35BD1EC9u * ((0x59C3AF2Du * v15 - 0x2232E0F1u * (v15 >> 16)) >> 16);
                    v5 = res + v14;
                    --v8;
                } while (v8 != 0);
                if (length - 2 - 2 * v18 == 1)
                {
                    uint v16 = (dwordData[2 * v19] + res) * v10 - 0x10FA9605u * ((dwordData[2 * v19] + res) >> 16);
                    uint v17 = 0x39646B9Fu * (v16 >> 16) + 0x28DBA395u * v16 - 0x3C101569u * ((0x689B6B9Fu * (v16 >> 16) + 0x79F8A395u * v16) >> 16);
                    res = 0x35BD1EC9u * ((0x59C3AF2Du * (v17 * v9 - 0x3CE8EC25u * (v17 >> 16)) - 0x2232E0F1u * ((v17 * v9 - 0x3CE8EC25u * (v17 >> 16)) >> 16)) >> 16) + 0x2A18AF2Du * (v17 * v9 - 0x3CE8EC25u * (v17 >> 16)) - 0xFD6BE0F1u * ((v17 * v9 - 0x3CE8EC25u * (v17 >> 16)) >> 16);
                    v5 += res + v17;
                }
                BitConverter.GetBytes(res).CopyTo(result, 0);
                BitConverter.GetBytes(v5).CopyTo(result, 4);
                return result;
            }
        }

        private static byte[] Part2(byte[] data, byte[] hashedData)
        {
            byte[] result = new byte[8];
            unchecked
            {
                uint length = (uint)((((data.Length >> 2) & 1) < 1 ? 1 : 0) + (data.Length >> 2) - 1);
                uint[] dwordData = new uint[length];
                uint[] dwordMd5 = new uint[4];
                for (int i = 0; i < dwordData.Length; i++) dwordData[i] = BitConverter.ToUInt32(data, i * 4);
                dwordMd5[0] = BitConverter.ToUInt32(hashedData, 0);
                dwordMd5[1] = BitConverter.ToUInt32(hashedData, 4);
                dwordMd5[2] = BitConverter.ToUInt32(hashedData, 8);
                dwordMd5[3] = BitConverter.ToUInt32(hashedData, 12);
                if (length <= 1 || (length & 1) == 1) return result;

                uint v5 = 0, v6 = 0, v7 = 0;
                uint v25 = (length - 2) >> 1;
                uint v21 = dwordMd5[0] | 1;
                uint v22 = dwordMd5[1] | 1;
                uint v23 = 0xB1110000u * v21;
                uint v24 = 0x16F50000u * v22;
                uint v8 = v25 + 1;
                do
                {
                    v6 += 2;
                    uint v9 = (dwordData[v6 - 2] + v5) * v23 - 0x30674EEFu * (v21 * (dwordData[v6 - 2] + v5) >> 16);
                    uint v10 = v9 >> 16;
                    uint v11 = 0xE9B30000u * v10 + 0x12CEB96Du * ((0x5B9F0000u * v9 - 0x78F7A461u * v10) >> 16);
                    uint v12 = 0x1D830000u * v11 + 0x257E1D83u * (v11 >> 16);
                    uint v13 = ((v12 + dwordData[v6 - 1]) * v24 - 0x5D8BE90Bu * ((v22 * (v12 + dwordData[v6 - 1])) >> 16)) >> 16;
                    uint v14 = 0x96FF0000u * ((v12 + dwordData[v6 - 1]) * v24 - 0x5D8BE90Bu * ((v22 * (v12 + dwordData[v6 - 1])) >> 16)) - 0x2C7C6901u * v13 >> 16;
                    v5 = 0xF2310000u * v14 - 0x405B6097u * ((0x7C932B89u * v14 - 0x5C890000u * v13) >> 16);
                    v7 += v5 + v12;
                    --v8;
                } while (v8 != 0);
                if (length - 2 - 2 * v25 == 1)
                {
                    uint v15 = 0xB1110000u * v21 * (dwordData[2 * (v25 + 1)] + v5) - 0x30674EEFu * (v21 * (dwordData[2 * (v25 + 1)] + v5) >> 16);
                    uint v16 = v15 >> 16;
                    uint v17 = (0x5B9F0000u * v15 - 0x78F7A461u * (v15 >> 16)) >> 16;
                    uint v18 = 0x257E1D83u * ((0xE9B30000u * v16 + 0x12CEB96Du * v17) >> 16) + 0x3BC70000u * v17;
                    uint v19 = (0x16F50000u * v18 * v22 - 0x5D8BE90Bu * (v18 * v22 >> 16)) >> 16;
                    uint v20 = (0x96FF0000u * (0x16F50000u * v18 * v22 - 0x5D8BE90Bu * (v18 * v22 >> 16)) - 0x2C7C6901u * v19) >> 16;
                    v5 = 0xF2310000u * v20 - 0x405B6097u * ((0x7C932B89u * v20 - 0x5C890000u * v19) >> 16);
                    v7 += v5 + v18;
                }
                BitConverter.GetBytes(v5).CopyTo(result, 0);
                BitConverter.GetBytes(v7).CopyTo(result, 4);
                return result;
            }
        }
    }

    // ── Установка, регистрация и удаление ────────────────────────────────────

    internal static class Installer
    {
        public static bool IsInstalled
        {
            get { return File.Exists(AppInfo.TargetExe); }
        }

        private static void Report(ReportProgress callback, int percent, string text)
        {
            if (callback != null) callback(percent, text);
        }

        public static void Install(InstallOptions options, ReportProgress report)
        {
            Report(report, 3, "Подготовка…");
            StopInstalledKadr();
            Directory.CreateDirectory(AppInfo.InstallDir);

            Report(report, 12, "Копирование программы…");
            ExtractPayload();
            CopyUninstaller();

            Report(report, 30, "Регистрация программы…");
            RegisterFileTypes();

            if (options.MakeDefault)
            {
                Report(report, 45, "Назначение программы по умолчанию…");
                string sid = WindowsIdentity.GetCurrent().User.Value;
                int total = AppInfo.Extensions.Length;
                for (int i = 0; i < total; i++)
                {
                    SetUserChoice(AppInfo.Extensions[i], AppInfo.ProgId, sid);
                    Report(report, 45 + (int)(36.0 * (i + 1) / total), "Назначение программы по умолчанию… (" + (i + 1) + " из " + total + ")");
                }
            }

            Report(report, 83, "Создание ярлыков…");
            CreateShortcuts(options.DesktopShortcut);

            Report(report, 92, "Завершение…");
            WriteUninstallEntry();
            NotifyAssocChanged();
            Report(report, 100, "Готово");
        }

        public static void Uninstall(bool removeSettings, ReportProgress report)
        {
            Report(report, 5, "Удаление ярлыков…");
            StopInstalledKadr();
            RemoveShortcuts();

            Report(report, 25, "Удаление регистрации…");
            RemoveRegistration();
            NotifyAssocChanged();

            if (removeSettings)
            {
                Report(report, 42, "Удаление настроек…");
                TryDeleteDirectory(AppInfo.SettingsDir);
            }

            Report(report, 60, "Удаление файлов программы…");
            string self = Application.ExecutablePath;
            bool fromInstallDir = string.Equals(
                Path.GetDirectoryName(self).TrimEnd('\\'),
                AppInfo.InstallDir.TrimEnd('\\'),
                StringComparison.OrdinalIgnoreCase);

            if (Directory.Exists(AppInfo.InstallDir))
            {
                foreach (string file in Directory.GetFiles(AppInfo.InstallDir))
                {
                    if (fromInstallDir && string.Equals(file, self, StringComparison.OrdinalIgnoreCase)) continue;
                    try { File.Delete(file); } catch { }
                }
                foreach (string dir in Directory.GetDirectories(AppInfo.InstallDir))
                {
                    TryDeleteDirectory(dir);
                }
                if (fromInstallDir)
                {
                    ScheduleSelfDelete(AppInfo.InstallDir);
                }
                else
                {
                    TryDeleteDirectory(AppInfo.InstallDir);
                }
            }
            Report(report, 100, "Готово");
        }

        // ── Файлы ────────────────────────────────────────────────────────────

        private static void StopInstalledKadr()
        {
            string dir = AppInfo.InstallDir.TrimEnd('\\') + "\\";
            Process[] processes;
            try { processes = Process.GetProcessesByName("Kadr"); }
            catch { return; }
            foreach (Process p in processes)
            {
                try
                {
                    string path = p.MainModule.FileName;
                    if (path != null && path.StartsWith(dir, StringComparison.OrdinalIgnoreCase))
                    {
                        p.CloseMainWindow();
                        if (!p.WaitForExit(1500))
                        {
                            p.Kill();
                            p.WaitForExit(1500);
                        }
                    }
                }
                catch
                {
                }
            }
        }

        private static void ExtractPayload()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream res = asm.GetManifestResourceStream(AppInfo.PayloadResource))
            {
                if (res == null) throw new InvalidOperationException("В установщике отсутствуют файлы программы.");
                string tmp = AppInfo.TargetExe + ".tmp";
                using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] buffer = new byte[81920];
                    int read;
                    while ((read = res.Read(buffer, 0, buffer.Length)) > 0) fs.Write(buffer, 0, read);
                }
                if (File.Exists(AppInfo.TargetExe)) File.Delete(AppInfo.TargetExe);
                File.Move(tmp, AppInfo.TargetExe);
            }
        }

        private static void CopyUninstaller()
        {
            try
            {
                string self = Application.ExecutablePath;
                if (string.Equals(self, AppInfo.UninstallerExe, StringComparison.OrdinalIgnoreCase)) return;
                if (File.Exists(AppInfo.UninstallerExe)) File.Delete(AppInfo.UninstallerExe);
                File.Copy(self, AppInfo.UninstallerExe, true);
            }
            catch
            {
                // Если файл удаления занят (например, открыт в проводнике), установка продолжится.
            }
        }

        private static void ScheduleSelfDelete(string installDir)
        {
            try
            {
                string exe = Path.Combine(installDir, "uninstall.exe");
                string args = "/c ping -n 3 127.0.0.1 >nul & del /f /q \"" + exe + "\" >nul 2>&1 & rmdir /s /q \"" + installDir + "\" >nul 2>&1";
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", args);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.WorkingDirectory = Path.GetTempPath();
                Process.Start(psi);
            }
            catch
            {
            }
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
            catch
            {
            }
        }

        // ── Ярлыки ───────────────────────────────────────────────────────────

        private static void CreateShortcuts(bool desktop)
        {
            CreateShortcut(AppInfo.StartMenuLnk, AppInfo.TargetExe, "", "Кадр — просмотр изображений");
            if (desktop) CreateShortcut(AppInfo.DesktopLnk, AppInfo.TargetExe, "", "Кадр — просмотр изображений");
        }

        private static void RemoveShortcuts()
        {
            string[] links = new string[] { AppInfo.StartMenuLnk, AppInfo.DesktopLnk };
            foreach (string lnk in links)
            {
                try
                {
                    if (File.Exists(lnk)) File.Delete(lnk);
                }
                catch
                {
                }
            }
        }

        private static void CreateShortcut(string lnkPath, string targetExe, string arguments, string description)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            try
            {
                object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(targetExe) });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe + ",0" });
                if (!string.IsNullOrEmpty(description))
                {
                    scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                }
                if (!string.IsNullOrEmpty(arguments))
                {
                    scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments });
                }
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                Marshal.FinalReleaseComObject(shortcut);
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }

        // ── Реестр: регистрация программы ────────────────────────────────────

        private static void RegisterFileTypes()
        {
            string icon = "\"" + AppInfo.TargetExe + "\",0";
            string command = "\"" + AppInfo.TargetExe + "\" \"%1\"";

            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + AppInfo.ProgId))
            {
                k.SetValue("", "Изображение «Кадр»", RegistryValueKind.String);
            }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + AppInfo.ProgId + @"\DefaultIcon"))
            {
                k.SetValue("", icon, RegistryValueKind.String);
            }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + AppInfo.ProgId + @"\shell\open\command"))
            {
                k.SetValue("", command, RegistryValueKind.String);
            }

            string appKey = @"Software\Classes\Applications\Kadr.exe";
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(appKey))
            {
                k.SetValue("FriendlyAppName", "Кадр", RegistryValueKind.String);
            }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(appKey + @"\DefaultIcon"))
            {
                k.SetValue("", icon, RegistryValueKind.String);
            }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(appKey + @"\shell\open\command"))
            {
                k.SetValue("", command, RegistryValueKind.String);
            }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(appKey + @"\SupportedTypes"))
            {
                foreach (string ext in AppInfo.Extensions) k.SetValue(ext, "", RegistryValueKind.String);
            }

            foreach (string ext in AppInfo.Extensions)
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ext + @"\OpenWithProgids"))
                {
                    k.SetValue(AppInfo.ProgId, "", RegistryValueKind.String);
                }
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\OpenWithProgids"))
                    {
                        k.SetValue(AppInfo.ProgId, new byte[0], RegistryValueKind.None);
                    }
                }
                catch
                {
                }
            }
        }

        // Удаляет раздел UserChoice через родительский ключ FileExts\<ext>.
        // Это работает и для ключей, защищённых системой (явный запрет SetValue в списке управления доступом):
        // у родительского ключа запрета нет, а новый ключ UserChoice создаётся с обычными правами.
        private static int DeleteUserChoiceViaParent(string ext)
        {
            string parentPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext;
            IntPtr parent;
            int rc = NativeMethods.RegOpenKeyEx(new IntPtr(NativeMethods.HKEY_CURRENT_USER), parentPath, 0, 0x20006, out parent);
            if (rc != 0) return rc;
            try
            {
                return NativeMethods.RegDeleteTree(parent, "UserChoice");
            }
            finally
            {
                NativeMethods.RegCloseKey(parent);
            }
        }

        private static bool SetUserChoice(string ext, string progId, string sid)
        {
            string subKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\UserChoice";
            for (int attempt = 0; attempt < 6; attempt++)
            {
                bool wrote = false;
                string hash = null;
                try
                {
                    DeleteUserChoiceViaParent(ext);
                    try { Registry.CurrentUser.DeleteSubKeyTree(subKey, false); }
                    catch { }
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(subKey))
                    {
                        if (k == null) return false;
                        k.SetValue("ProgId", progId, RegistryValueKind.String);
                        long ft = AssocHash.GetKeyLastWriteTime(subKey);
                        if (ft == 0) return false;
                        hash = AssocHash.Compute(ext, sid, progId, ft);
                        k.SetValue("Hash", hash, RegistryValueKind.String);
                    }
                    wrote = true;
                }
                catch
                {
                    wrote = false;
                }
                if (wrote)
                {
                    long ft2 = AssocHash.GetKeyLastWriteTime(subKey);
                    string check = AssocHash.Compute(ext, sid, progId, ft2);
                    if (string.Equals(check, hash, StringComparison.Ordinal)) return true;
                }
                Thread.Sleep(60);
            }
            return false;
        }

        private static void WriteUninstallEntry()
        {
            long size = 0;
            try
            {
                foreach (string f in Directory.GetFiles(AppInfo.InstallDir)) size += new FileInfo(f).Length;
            }
            catch
            {
            }

            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Kadr"))
            {
                k.SetValue("DisplayName", AppInfo.DisplayName, RegistryValueKind.String);
                k.SetValue("DisplayVersion", AppInfo.Version, RegistryValueKind.String);
                k.SetValue("Publisher", "Кадр", RegistryValueKind.String);
                k.SetValue("DisplayIcon", "\"" + AppInfo.TargetExe + "\",0", RegistryValueKind.String);
                k.SetValue("InstallLocation", AppInfo.InstallDir, RegistryValueKind.String);
                k.SetValue("UninstallString", "\"" + AppInfo.UninstallerExe + "\"", RegistryValueKind.String);
                k.SetValue("QuietUninstallString", "\"" + AppInfo.UninstallerExe + "\" /S", RegistryValueKind.String);
                k.SetValue("EstimatedSize", (int)Math.Max(1, size / 1024), RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        // ── Реестр: удаление регистрации ─────────────────────────────────────

        private static void RemoveRegistration()
        {
            DeleteKeyTree(@"Software\Classes\" + AppInfo.ProgId);
            DeleteKeyTree(@"Software\Classes\Applications\Kadr.exe");
            DeleteKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Kadr");

            foreach (string ext in AppInfo.Extensions)
            {
                RemoveValueAndCleanup(@"Software\Classes\" + ext + @"\OpenWithProgids", AppInfo.ProgId, true);
                RemoveValueAndCleanup(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\OpenWithProgids", AppInfo.ProgId, false);
                RemoveUserChoiceIfOurs(ext);
            }
        }

        private static void DeleteKeyTree(string subKey)
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(subKey, false); }
            catch { }
        }

        private static void RemoveUserChoiceIfOurs(string ext)
        {
            string subKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\UserChoice";
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(subKey, false))
                {
                    if (k == null) return;
                    string progId = k.GetValue("ProgId") as string;
                    if (!string.Equals(progId, AppInfo.ProgId, StringComparison.OrdinalIgnoreCase)) return;
                }
                try { Registry.CurrentUser.DeleteSubKeyTree(subKey, false); }
                catch { }
                using (RegistryKey check = Registry.CurrentUser.OpenSubKey(subKey, false))
                {
                    if (check != null)
                    {
                        check.Close();
                        DeleteUserChoiceViaParent(ext);
                    }
                }
            }
            catch
            {
            }
        }

        private static void RemoveValueAndCleanup(string subKey, string valueName, bool cleanupEmptyKeys)
        {
            try
            {
                bool empty = false;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(subKey, true))
                {
                    if (k == null) return;
                    k.DeleteValue(valueName, false);
                    empty = k.ValueCount == 0 && k.SubKeyCount == 0;
                }
                if (!cleanupEmptyKeys || !empty) return;

                Registry.CurrentUser.DeleteSubKey(subKey, false);
                int idx = subKey.LastIndexOf('\\');
                if (idx <= 0) return;
                string parentPath = subKey.Substring(0, idx);
                bool deleteParent = false;
                using (RegistryKey parent = Registry.CurrentUser.OpenSubKey(parentPath, false))
                {
                    if (parent != null && parent.SubKeyCount == 0)
                    {
                        string[] names = parent.GetValueNames();
                        if (names.Length == 0)
                        {
                            deleteParent = true;
                        }
                        else if (names.Length == 1 && names[0].Length == 0)
                        {
                            string def = parent.GetValue("") as string;
                            if (string.IsNullOrEmpty(def)) deleteParent = true;
                        }
                    }
                }
                if (deleteParent) Registry.CurrentUser.DeleteSubKeyTree(parentPath, false);
            }
            catch
            {
            }
        }

        public static void NotifyAssocChanged()
        {
            try { NativeMethods.SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); }
            catch { }
        }
    }

    // ── Вспомогательная графика ──────────────────────────────────────────────

    internal static class Gfx
    {
        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Max(0f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
            if (d <= 0.01f)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // ── Кнопка с акцентной заливкой ──────────────────────────────────────────

    internal sealed class AccentButton : Control
    {
        private Color _baseColor = Color.FromArgb(0x5B, 0x6C, 0xFF);
        private Color _hoverColor = Color.FromArgb(0x4C, 0x5D, 0xF5);
        private Color _pressedColor = Color.FromArgb(0x40, 0x50, 0xE2);
        private Color _disabledColor = Color.FromArgb(0xC3, 0xC9, 0xDB);
        private bool _hover;
        private bool _down;
        public int CornerRadius = 10;

        public AccentButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            Cursor = Cursors.Hand;
        }

        public void SetPalette(Color baseColor, Color hoverColor, Color pressedColor, Color disabledColor)
        {
            _baseColor = baseColor;
            _hoverColor = hoverColor;
            _pressedColor = pressedColor;
            _disabledColor = disabledColor;
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            _hover = false;
            _down = false;
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentColor = Parent != null ? Parent.BackColor : Color.White;
            using (SolidBrush bg = new SolidBrush(parentColor))
            {
                g.FillRectangle(bg, ClientRectangle);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = !Enabled ? _disabledColor : (_down ? _pressedColor : (_hover ? _hoverColor : _baseColor));
            RectangleF r = new RectangleF(0, 0, Width, Height);
            using (GraphicsPath path = Gfx.RoundRect(r, CornerRadius))
            using (SolidBrush b = new SolidBrush(fill))
            {
                g.FillPath(b, path);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), Enabled ? ForeColor : Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }

    // ── Тонкая полоса прогресса ──────────────────────────────────────────────

    internal sealed class SlimProgress : Control
    {
        private int _value;

        public int Value
        {
            get { return _value; }
            set
            {
                int v = Math.Max(0, Math.Min(100, value));
                if (v != _value)
                {
                    _value = v;
                    Invalidate();
                }
            }
        }

        public SlimProgress()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentColor = Parent != null ? Parent.BackColor : Color.White;
            using (SolidBrush bg = new SolidBrush(parentColor))
            {
                g.FillRectangle(bg, ClientRectangle);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float radius = Height / 2f;
            using (GraphicsPath track = Gfx.RoundRect(new RectangleF(0, 0, Width, Height), radius))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(0xE4, 0xE8, 0xF2)))
            {
                g.FillPath(b, track);
            }
            if (_value > 0)
            {
                float w = Math.Max(Height, Width * _value / 100f);
                using (GraphicsPath fill = Gfx.RoundRect(new RectangleF(0, 0, w, Height), radius))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(0x5B, 0x6C, 0xFF)))
                {
                    g.FillPath(b, fill);
                }
            }
        }
    }

    // ── Базовое окно мастера ─────────────────────────────────────────────────

    internal class WizardForm : Form
    {
        protected const int DesignWidth = 580;
        protected const int DesignHeight = 440;

        protected readonly float UiScale = 1f;
        protected Panel Header;
        protected Panel Body;
        protected Panel Footer;
        protected Label StatusLabel;
        protected SlimProgress Progress;
        protected AccentButton Primary;
        protected AccentButton Secondary;

        private readonly string _headerTitle;
        private readonly string _headerSubtitle;
        private bool _dragging;
        private bool _closeHover;
        private Point _dragStart;
        private Point _dragOrigin;

        public WizardForm(string windowTitle, string headerTitle, string headerSubtitle)
        {
            _headerTitle = headerTitle;
            _headerSubtitle = headerSubtitle;

            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                UiScale = g.DpiX / 96f;
            }
            if (UiScale < 1f) UiScale = 1f;
            if (UiScale > 3f) UiScale = 3f;

            AutoScaleMode = AutoScaleMode.None;
            Text = windowTitle;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(DesignWidth), S(DesignHeight));
            BackColor = Color.White;
            DoubleBuffered = true;
            KeyPreview = true;
            Font = new Font("Segoe UI", 9f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            Header = new Panel();
            Header.Location = new Point(0, 0);
            Header.Size = new Size(S(DesignWidth), S(110));
            Header.Paint += OnHeaderPaint;
            Header.MouseDown += OnHeaderMouseDown;
            Header.MouseMove += OnHeaderMouseMove;
            Header.MouseUp += OnHeaderMouseUp;
            Header.MouseLeave += OnHeaderMouseLeave;
            Header.MouseClick += OnHeaderMouseClick;
            Controls.Add(Header);

            Body = new Panel();
            Body.Location = new Point(0, S(110));
            Body.Size = new Size(S(DesignWidth), S(258));
            Body.BackColor = Color.White;
            Controls.Add(Body);

            Footer = new Panel();
            Footer.Location = new Point(0, S(368));
            Footer.Size = new Size(S(DesignWidth), S(72));
            Footer.BackColor = Color.FromArgb(0xF4, 0xF6, 0xFB);
            Footer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(0xE3, 0xE7, 0xF0), 1f))
                {
                    e.Graphics.DrawLine(p, 0, 0, Footer.Width, 0);
                }
            };
            Controls.Add(Footer);

            Label note = new Label();
            note.Text = "Кадр " + AppInfo.Version + " · лицензия MIT";
            note.AutoSize = true;
            note.Font = new Font("Segoe UI", 8.5f);
            note.ForeColor = Color.FromArgb(0x8A, 0x92, 0xA6);
            note.BackColor = Footer.BackColor;
            note.Location = new Point(S(32), S(396) - Footer.Top);
            Footer.Controls.Add(note);

            StatusLabel = new Label();
            StatusLabel.AutoSize = false;
            StatusLabel.AutoEllipsis = true;
            StatusLabel.Location = new Point(S(32), S(304) - Body.Top);
            StatusLabel.Size = new Size(S(516), S(24));
            StatusLabel.Font = new Font("Segoe UI", 9.5f);
            StatusLabel.ForeColor = Color.FromArgb(0x5A, 0x62, 0x75);
            StatusLabel.BackColor = Color.White;
            Body.Controls.Add(StatusLabel);

            Progress = new SlimProgress();
            Progress.Location = new Point(S(32), S(338) - Body.Top);
            Progress.Size = new Size(S(516), S(8));
            Progress.Visible = false;
            Body.Controls.Add(Progress);

            Secondary = new AccentButton();
            Secondary.Text = "Отмена";
            Secondary.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
            Secondary.ForeColor = Color.FromArgb(0x3A, 0x42, 0x58);
            Secondary.CornerRadius = S(10);
            Secondary.Location = new Point(S(256), S(384) - Footer.Top);
            Secondary.Size = new Size(S(110), S(40));
            Secondary.SetPalette(Color.FromArgb(0xE8, 0xEB, 0xF4), Color.FromArgb(0xDC, 0xE0, 0xEE), Color.FromArgb(0xCF, 0xD4, 0xE6), Color.FromArgb(0xF0, 0xF1, 0xF6));
            Secondary.Click += delegate { OnCancelClicked(); };
            Footer.Controls.Add(Secondary);

            Primary = new AccentButton();
            Primary.Text = "Установить";
            Primary.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            Primary.ForeColor = Color.White;
            Primary.CornerRadius = S(10);
            Primary.Location = new Point(S(378), S(384) - Footer.Top);
            Primary.Size = new Size(S(170), S(40));
            Primary.Click += delegate { OnPrimaryClicked(); };
            Footer.Controls.Add(Primary);
        }

        // Размеры в условных пикселях 96 DPI умножаются на масштаб экрана.
        protected int S(float value)
        {
            return (int)Math.Round(value * UiScale);
        }

        protected virtual void OnPrimaryClicked()
        {
        }

        protected virtual void OnCancelClicked()
        {
            Close();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int preference = 2; // DWMWCP_ROUND
                NativeMethods.DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int));
            }
            catch
            {
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                OnCancelClicked();
            }
        }

        // ── Заголовок: рисование, перетаскивание, кнопка закрытия ────────────

        private Rectangle CloseRect
        {
            get { return new Rectangle(S(DesignWidth - 46), S(10), S(36), S(36)); }
        }

        private void OnHeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (CloseRect.Contains(e.Location)) return;
            _dragging = true;
            _dragStart = Cursor.Position;
            _dragOrigin = Location;
            Header.Capture = true;
        }

        private void OnHeaderMouseUp(object sender, MouseEventArgs e)
        {
            if (_dragging)
            {
                _dragging = false;
                Header.Capture = false;
            }
        }

        private void OnHeaderMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragging)
            {
                Point now = Cursor.Position;
                Location = new Point(_dragOrigin.X + (now.X - _dragStart.X), _dragOrigin.Y + (now.Y - _dragStart.Y));
                return;
            }
            bool hover = CloseRect.Contains(e.Location);
            if (hover != _closeHover)
            {
                _closeHover = hover;
                Header.Cursor = hover ? Cursors.Hand : Cursors.Default;
                Rectangle r = CloseRect;
                r.Inflate(S(4), S(4));
                Header.Invalidate(r);
            }
        }

        private void OnHeaderMouseLeave(object sender, EventArgs e)
        {
            if (_dragging) return;
            if (_closeHover)
            {
                _closeHover = false;
                Header.Cursor = Cursors.Default;
                Header.Invalidate();
            }
        }

        private void OnHeaderMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && CloseRect.Contains(e.Location))
            {
                OnCancelClicked();
            }
        }

        private void OnHeaderPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int w = Header.Width;
            int h = Header.Height;

            using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, w + 1, h + 1), Color.FromArgb(0x56, 0x67, 0xFA), Color.FromArgb(0x8B, 0x5C, 0xF6), 25f))
            {
                g.FillRectangle(bg, 0, 0, w, h);
            }
            using (SolidBrush soft = new SolidBrush(Color.FromArgb(16, 255, 255, 255)))
            {
                g.FillEllipse(soft, w - S(140), -S(80), S(230), S(230));
                g.FillEllipse(soft, w - S(210), S(40), S(120), S(120));
            }

            DrawLogo(g, new RectangleF(S(28), S(31), S(48), S(48)));

            using (Font titleFont = new Font("Segoe UI", 21f, FontStyle.Bold))
            using (Font subtitleFont = new Font("Segoe UI", 9.5f))
            {
                TextRenderer.DrawText(g, _headerTitle, titleFont, new Point(S(90), S(20)), Color.White);
                TextRenderer.DrawText(g, _headerSubtitle, subtitleFont, new Point(S(92), S(63)), Color.FromArgb(226, 231, 255));
            }

            Rectangle cr = CloseRect;
            if (_closeHover)
            {
                using (GraphicsPath p = Gfx.RoundRect(new RectangleF(cr.X, cr.Y, cr.Width, cr.Height), cr.Width * 0.42f))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(50, 255, 255, 255)))
                {
                    g.FillPath(b, p);
                }
            }
            float pad = cr.Width * 0.32f;
            float x1 = cr.X + pad;
            float y1 = cr.Y + pad;
            float x2 = cr.Right - pad;
            float y2 = cr.Bottom - pad;
            using (Pen pen = new Pen(Color.White, Math.Max(1.6f, cr.Width * 0.055f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, x1, y1, x2, y2);
                g.DrawLine(pen, x2, y1, x1, y2);
            }
        }

        private static void DrawLogo(Graphics g, RectangleF r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Gfx.RoundRect(r, r.Width * 0.28f))
            using (LinearGradientBrush b = new LinearGradientBrush(r, Color.FromArgb(0x6C, 0x8B, 0xFF), Color.FromArgb(0xA6, 0x6B, 0xFF), 60f))
            {
                g.FillPath(b, path);
            }
            using (SolidBrush white = new SolidBrush(Color.White))
            {
                float x = r.X;
                float y = r.Y;
                float w = r.Width;
                float h = r.Height;
                g.FillEllipse(white, x + w * 0.60f, y + h * 0.20f, w * 0.17f, w * 0.17f);
                PointF[] points = new PointF[]
                {
                    new PointF(x + w * 0.18f, y + h * 0.74f),
                    new PointF(x + w * 0.40f, y + h * 0.46f),
                    new PointF(x + w * 0.55f, y + h * 0.61f),
                    new PointF(x + w * 0.65f, y + h * 0.52f),
                    new PointF(x + w * 0.82f, y + h * 0.74f)
                };
                g.FillPolygon(white, points);
            }
        }

        protected CheckBox MakeCheckBox(string text, int x, int y)
        {
            CheckBox box = new CheckBox();
            box.Text = text;
            box.AutoSize = true;
            box.Font = new Font("Segoe UI", 10.5f);
            box.ForeColor = Color.FromArgb(0x1E, 0x24, 0x38);
            box.BackColor = Color.White;
            box.UseVisualStyleBackColor = false;
            // Координата Y задаётся в системе всего окна; переводим её в координаты области настроек.
            box.Location = new Point(S(x), S(y) - Body.Top);
            return box;
        }

        protected Label MakeLabel(string text, float fontSize, bool bold, Color color, int x, int y, bool autoSize)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = new Font("Segoe UI", fontSize, bold ? FontStyle.Bold : FontStyle.Regular);
            label.ForeColor = color;
            label.BackColor = Color.White;
            label.AutoSize = autoSize;
            // Координата Y задаётся в системе всего окна; переводим её в координаты области настроек.
            label.Location = new Point(S(x), S(y) - Body.Top);
            return label;
        }
    }

    // ── Окно установки ───────────────────────────────────────────────────────

    internal sealed class SetupForm : WizardForm
    {
        private readonly CheckBox _chkDefault;
        private readonly CheckBox _chkDesktop;
        private readonly CheckBox _chkLaunch;
        private bool _working;
        private bool _installedOk;
        private bool _launchAfterClose;
        private InstallOptions _options;

        public SetupForm()
            : base("Установка «Кадр»", "Кадр", "Бесплатный просмотрщик изображений для Windows")
        {
            Body.Controls.Add(MakeLabel("Установка в профиль пользователя — права администратора не требуются.", 9.5f, false, Color.FromArgb(0x5A, 0x62, 0x75), 32, 126, true));

            _chkDefault = MakeCheckBox("Сделать «Кадр» программой по умолчанию для изображений", 32, 162);
            _chkDefault.Checked = true;
            Body.Controls.Add(_chkDefault);

            Body.Controls.Add(MakeLabel("JPG, PNG, GIF, BMP, TIFF, ICO, WebP, AVIF, HEIC, JPEG XR — файлы не изменяются", 8.5f, false, Color.FromArgb(0x86, 0x8E, 0xA2), 54, 192, true));

            _chkDesktop = MakeCheckBox("Создать ярлык на рабочем столе", 32, 224);
            Body.Controls.Add(_chkDesktop);

            _chkLaunch = MakeCheckBox("Запустить «Кадр» после установки", 32, 258);
            _chkLaunch.Checked = true;
            Body.Controls.Add(_chkLaunch);

            Primary.Text = "Установить";
            StatusLabel.Text = Installer.IsInstalled
                ? "«Кадр» уже установлен — можно обновить установку."
                : "Нажмите «Установить», чтобы начать.";
        }

        protected override void OnPrimaryClicked()
        {
            if (_working) return;
            if (_installedOk)
            {
                Close();
                return;
            }

            _options = new InstallOptions();
            _options.MakeDefault = _chkDefault.Checked;
            _options.DesktopShortcut = _chkDesktop.Checked;
            _options.Launch = _chkLaunch.Checked;

            _working = true;
            _chkDefault.Enabled = false;
            _chkDesktop.Enabled = false;
            _chkLaunch.Enabled = false;
            Primary.Enabled = false;
            Secondary.Visible = false;
            Progress.Visible = true;
            Progress.Value = 0;
            StatusLabel.ForeColor = Color.FromArgb(0x5A, 0x62, 0x75);
            StatusLabel.Text = "Подготовка…";

            InstallOptions options = _options;
            Thread worker = new Thread(delegate()
            {
                try
                {
                    Installer.Install(options, Report);
                    BeginInvoke((MethodInvoker)FinishSuccess);
                }
                catch (Exception ex)
                {
                    BeginInvoke((MethodInvoker)delegate { FinishError(ex); });
                }
            });
            worker.IsBackground = true;
            worker.Start();
        }

        protected override void OnCancelClicked()
        {
            if (_working) return;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_working)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
            if (!e.Cancel && _installedOk && _launchAfterClose)
            {
                _launchAfterClose = false;
                try { Process.Start(AppInfo.TargetExe); }
                catch { }
            }
        }

        private void Report(int percent, string text)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (IsDisposed) return;
                    Progress.Value = percent;
                    StatusLabel.Text = text;
                });
            }
            catch
            {
            }
        }

        private void FinishSuccess()
        {
            if (IsDisposed) return;
            _working = false;
            _installedOk = true;
            _launchAfterClose = _options != null && _options.Launch;
            Progress.Value = 100;
            StatusLabel.ForeColor = Color.FromArgb(0x14, 0x8A, 0x4B);
            StatusLabel.Text = _options != null && _options.MakeDefault
                ? "Готово! «Кадр» установлен и назначен по умолчанию для изображений."
                : "Готово! «Кадр» установлен.";
            Primary.Text = "Закрыть";
            Primary.Enabled = true;
            Primary.Focus();
        }

        private void FinishError(Exception ex)
        {
            if (IsDisposed) return;
            _working = false;
            _installedOk = false;
            Progress.Visible = false;
            StatusLabel.ForeColor = Color.FromArgb(0xD6, 0x3C, 0x42);
            StatusLabel.Text = "Не удалось установить: " + ex.Message;
            Primary.Text = "Повторить";
            Primary.Enabled = true;
            Secondary.Visible = true;
            _chkDefault.Enabled = true;
            _chkDesktop.Enabled = true;
            _chkLaunch.Enabled = true;
        }
    }

    // ── Окно удаления ────────────────────────────────────────────────────────

    internal sealed class UninstallForm : WizardForm
    {
        private readonly CheckBox _chkSettings;
        private bool _working;
        private bool _done;

        public UninstallForm()
            : base("Удаление «Кадр»", "Удаление «Кадр»", "Просмотрщик изображений для Windows")
        {
            Body.Controls.Add(MakeLabel("Удалить «Кадр» с этого компьютера?", 12.5f, true, Color.FromArgb(0x1E, 0x24, 0x38), 32, 122, true));

            Label desc = MakeLabel("Программа, ярлыки и регистрация «Кадр» по умолчанию для изображений будут удалены. Настройки в %APPDATA%\\Kadr (тема, избранное, недавние файлы) останутся, если не выбрать пункт ниже.", 9.5f, false, Color.FromArgb(0x5A, 0x62, 0x75), 32, 156, false);
            desc.Size = new Size(S(516), S(82));
            Body.Controls.Add(desc);

            _chkSettings = MakeCheckBox("Также удалить настройки, избранное и список недавних файлов", 32, 256);
            Body.Controls.Add(_chkSettings);

            Primary.Text = "Удалить";
            Primary.SetPalette(Color.FromArgb(0xE5, 0x48, 0x4D), Color.FromArgb(0xD6, 0x3C, 0x42), Color.FromArgb(0xBC, 0x32, 0x38), Color.FromArgb(0xE3, 0xC4, 0xC6));
            StatusLabel.Text = Installer.IsInstalled
                ? "Нажмите «Удалить», чтобы продолжить."
                : "Файлы программы не найдены — будут удалены только ярлыки и записи реестра.";
        }

        protected override void OnPrimaryClicked()
        {
            if (_working) return;
            if (_done)
            {
                Close();
                return;
            }

            bool removeSettings = _chkSettings.Checked;
            _working = true;
            _chkSettings.Enabled = false;
            Primary.Enabled = false;
            Secondary.Visible = false;
            Progress.Visible = true;
            Progress.Value = 0;
            StatusLabel.ForeColor = Color.FromArgb(0x5A, 0x62, 0x75);
            StatusLabel.Text = "Подготовка…";

            Thread worker = new Thread(delegate()
            {
                try
                {
                    Installer.Uninstall(removeSettings, Report);
                    BeginInvoke((MethodInvoker)FinishSuccess);
                }
                catch (Exception ex)
                {
                    BeginInvoke((MethodInvoker)delegate { FinishError(ex); });
                }
            });
            worker.IsBackground = true;
            worker.Start();
        }

        protected override void OnCancelClicked()
        {
            if (_working) return;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_working)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }

        private void Report(int percent, string text)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (IsDisposed) return;
                    Progress.Value = percent;
                    StatusLabel.Text = text;
                });
            }
            catch
            {
            }
        }

        private void FinishSuccess()
        {
            if (IsDisposed) return;
            _working = false;
            _done = true;
            Progress.Value = 100;
            StatusLabel.ForeColor = Color.FromArgb(0x14, 0x8A, 0x4B);
            StatusLabel.Text = "Готово! «Кадр» удалён.";
            Primary.Text = "Закрыть";
            Primary.Enabled = true;
            Primary.Focus();
        }

        private void FinishError(Exception ex)
        {
            if (IsDisposed) return;
            _working = false;
            _done = false;
            Progress.Visible = false;
            StatusLabel.ForeColor = Color.FromArgb(0xD6, 0x3C, 0x42);
            StatusLabel.Text = "Не удалось удалить: " + ex.Message;
            Primary.Text = "Повторить";
            Primary.Enabled = true;
            Secondary.Visible = true;
            _chkSettings.Enabled = true;
        }
    }

    // ── Точка входа ──────────────────────────────────────────────────────────

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            bool silent = HasArg(args, "/S") || HasArg(args, "/silent");
            bool uninstall = HasArg(args, "/uninstall") || HasArg(args, "/U") || IsUninstallerLocation();

            if (silent)
            {
                try
                {
                    if (uninstall)
                    {
                        Installer.Uninstall(HasArg(args, "/removesettings"), null);
                    }
                    else
                    {
                        InstallOptions options = new InstallOptions();
                        options.MakeDefault = !HasArg(args, "/nodefault");
                        options.DesktopShortcut = HasArg(args, "/desktop");
                        options.Launch = HasArg(args, "/launch");
                        Installer.Install(options, null);
                    }
                    return 0;
                }
                catch
                {
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (uninstall)
            {
                Application.Run(new UninstallForm());
            }
            else
            {
                Application.Run(new SetupForm());
            }
            return 0;
        }

        private static bool IsUninstallerLocation()
        {
            try
            {
                string exe = Path.GetFullPath(Application.ExecutablePath);
                string expected = Path.GetFullPath(AppInfo.UninstallerExe);
                return string.Equals(exe, expected, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static bool HasArg(string[] args, string name)
        {
            if (args == null) return false;
            foreach (string arg in args)
            {
                if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}
