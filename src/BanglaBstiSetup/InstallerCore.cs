using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using Microsoft.Win32;

namespace BanglaBstiSetup
{
    public enum OsArch
    {
        X86,
        X64,
        Arm64
    }

    [DataContract]
    public class InstallState
    {
        [DataMember]
        public string Version { get; set; }

        [DataMember]
        public string InstalledUtc { get; set; }

        [DataMember]
        public string Architecture { get; set; }

        [DataMember]
        public string Klid { get; set; }

        [DataMember]
        public string LayoutId { get; set; }

        [DataMember]
        public string DllName { get; set; }

        [DataMember]
        public string LayoutText { get; set; }
    }

    public class InstallStatus
    {
        public bool IsInstalled { get; set; }
        public string Klid { get; set; }
        public string LayoutId { get; set; }
        public OsArch Architecture { get; set; }
        public bool DllPresent { get; set; }
    }

    public sealed class InstallerCore
    {
        public const string AppVersion = "1.0.1";
        public const string LayoutDisplayName = "Jatiya BSTI";
        public const string ProductDisplayName = "Bangla BSTI (Jatiya) Keyboard Layout";
        public const string Publisher = "ekushey.org";
        public const string ProjectUrl = "https://github.com/ekushey-org/bangla-bsti-windows";
        public const string DllFileName = "kbdbsti.dll";
        public const string LanguageHex = "0845"; // bn-BD (Bangla - Bangladesh)
        public const string UninstallKeyName = "EkusheyBanglaBSTI";

        private const string KeyboardLayoutsRegPath = @"SYSTEM\CurrentControlSet\Control\Keyboard Layouts";
        private const string UninstallRegPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + UninstallKeyName;

        private const uint ILOT_INSTALL = 0x00000000;
        private const uint ILOT_UNINSTALL = 0x00000001;
        private const uint MOVEFILE_REPLACE_EXISTING = 0x00000001;
        private const uint MOVEFILE_DELAY_UNTIL_REBOOT = 0x00000004;

        private const ushort IMAGE_FILE_MACHINE_I386 = 0x014C;
        private const ushort IMAGE_FILE_MACHINE_AMD64 = 0x8664;
        private const ushort IMAGE_FILE_MACHINE_ARM64 = 0xAA64;

        public static string DataDir
        {
            get
            {
                string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                return Path.Combine(programData, "ekushey.org", "BanglaBstiSetup");
            }
        }

        public static string LogFilePath
        {
            get { return Path.Combine(DataDir, "setup.log"); }
        }

        public static string StateFilePath
        {
            get { return Path.Combine(DataDir, "state.json"); }
        }

        public static string InstalledExePath
        {
            get { return Path.Combine(DataDir, "Bangla-BSTI-Setup.exe"); }
        }

        private readonly Action<string> _uiLog;

        public InstallerCore(Action<string> uiLog)
        {
            _uiLog = uiLog;
        }

        private void Log(string message)
        {
            string line = string.Format(CultureInfo.InvariantCulture, "[{0:HH:mm:ss}] {1}", DateTime.Now, message);
            try
            {
                Directory.CreateDirectory(DataDir);
                File.AppendAllText(LogFilePath, line + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // Logging must never crash installation
            }

            if (_uiLog != null)
            {
                _uiLog(line);
            }
        }

        private void LogHeader(string action)
        {
            string header = string.Format(
                CultureInfo.InvariantCulture,
                "{0}=== {1} V{2} started {3:yyyy-MM-dd HH:mm:ss} ({4}\\{5}) ===",
                Environment.NewLine,
                action,
                AppVersion,
                DateTime.Now,
                Environment.UserDomainName,
                Environment.UserName);
            try
            {
                Directory.CreateDirectory(DataDir);
                File.AppendAllText(LogFilePath, header + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
            }

            if (_uiLog != null)
            {
                _uiLog(header.TrimStart());
            }
        }

        public static OsArch DetectOsArchitecture()
        {
            try
            {
                ushort processMachine;
                ushort nativeMachine;
                if (IsWow64Process2(Process.GetCurrentProcess().Handle, out processMachine, out nativeMachine))
                {
                    if (nativeMachine == IMAGE_FILE_MACHINE_ARM64)
                    {
                        return OsArch.Arm64;
                    }
                    if (nativeMachine == IMAGE_FILE_MACHINE_AMD64)
                    {
                        return OsArch.X64;
                    }
                    if (nativeMachine == IMAGE_FILE_MACHINE_I386)
                    {
                        return OsArch.X86;
                    }
                }
            }
            catch (EntryPointNotFoundException)
            {
                // Older Windows 10 builds prior to 1709
            }
            catch
            {
            }

            return Environment.Is64BitOperatingSystem ? OsArch.X64 : OsArch.X86;
        }

        public static string ArchLabel(OsArch arch)
        {
            switch (arch)
            {
                case OsArch.Arm64: return "ARM64";
                case OsArch.X64: return "x64";
                default: return "x86";
            }
        }

        public InstallStatus GetStatus()
        {
            OsArch arch = DetectOsArchitecture();
            string klid = null;
            string layoutId = null;

            using (RegistryKey layoutsKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                .OpenSubKey(KeyboardLayoutsRegPath, false))
            {
                if (layoutsKey != null)
                {
                    foreach (string sub in layoutsKey.GetSubKeyNames())
                    {
                        using (RegistryKey k = layoutsKey.OpenSubKey(sub, false))
                        {
                            if (k == null) continue;
                            string file = k.GetValue("Layout File") as string;
                            if (string.Equals(file, DllFileName, StringComparison.OrdinalIgnoreCase))
                            {
                                klid = sub.ToLowerInvariant();
                                layoutId = k.GetValue("Layout Id") as string;
                                break;
                            }
                        }
                    }
                }
            }

            string sys32 = GetNativeSystem32Path();
            bool dllPresent = File.Exists(Path.Combine(sys32, DllFileName));

            return new InstallStatus
            {
                IsInstalled = !string.IsNullOrEmpty(klid) && dllPresent,
                Klid = klid,
                LayoutId = layoutId,
                Architecture = arch,
                DllPresent = dllPresent
            };
        }

        public bool Install()
        {
            LogHeader("Install");
            OsArch arch = DetectOsArchitecture();
            Log("Detected OS architecture: " + ArchLabel(arch));

            string nativeResource;
            switch (arch)
            {
                case OsArch.Arm64:
                    nativeResource = "BanglaBstiSetup.Resources.kbdbsti.arm64.dll";
                    break;
                case OsArch.X64:
                    nativeResource = "BanglaBstiSetup.Resources.kbdbsti.x64.dll";
                    break;
                default:
                    nativeResource = "BanglaBstiSetup.Resources.kbdbsti.x86.dll";
                    break;
            }

            string sys32 = GetNativeSystem32Path();
            string sys32Dll = Path.Combine(sys32, DllFileName);
            Log("Installing native keyboard layout DLL (" + ArchLabel(arch) + ")...");
            ExtractResourceToSystemPath(nativeResource, sys32Dll);
            Log("Installed " + sys32Dll);

            if (arch == OsArch.X64 || arch == OsArch.Arm64)
            {
                string sysWow64 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SysWOW64");
                if (Directory.Exists(sysWow64))
                {
                    string wow64Dll = Path.Combine(sysWow64, DllFileName);
                    ExtractResourceToSystemPath("BanglaBstiSetup.Resources.kbdbsti.wow64.dll", wow64Dll);
                    Log("Installed WOW64 compatibility DLL in " + wow64Dll);
                }
            }

            string klid;
            string layoutId;
            AllocateOrReuseKlid(out klid, out layoutId);
            RegisterKeyboardLayoutInRegistry(klid, layoutId);
            Log(string.Format(
                CultureInfo.InvariantCulture,
                "Registered keyboard layout '{0}' (KLID {1}, Layout Id {2}).",
                LayoutDisplayName,
                klid,
                layoutId));

            string tipString = LanguageHex + ":" + klid;
            Log("Activating Bangla (Bangladesh) [bn-BD] with layout " + tipString + " via InstallLayoutOrTip...");
            bool activated = InstallLayoutOrTip(tipString, ILOT_INSTALL);
            if (!activated)
            {
                int err = Marshal.GetLastWin32Error();
                Log("InstallLayoutOrTip returned false (Win32 error " + err + "); retrying via InstallLayoutOrTipUserReg...");
                activated = InstallLayoutOrTipUserReg(null, null, null, tipString, ILOT_INSTALL);
            }

            if (!activated)
            {
                throw new InvalidOperationException(
                    "Windows failed to register input profile " + tipString + " via input.dll.");
            }
            Log("Activated '" + LayoutDisplayName + "' under Bangla (Bangladesh) without adding extra keyboards.");

            EnablePerWindowInputMethod();
            Log("Enabled per-window input method setting.");

            SaveState(new InstallState
            {
                Version = AppVersion,
                InstalledUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                Architecture = ArchLabel(arch),
                Klid = klid,
                LayoutId = layoutId,
                DllName = DllFileName,
                LayoutText = LayoutDisplayName
            });

            RegisterUninstaller();
            Log("Registered uninstaller in Windows Installed Apps.");
            Log("Done. Press Win + Space to switch between English and Bangla (Jatiya BSTI).");
            Log("Log saved to " + LogFilePath);
            return true;
        }

        public bool Uninstall(out bool rebootRecommended)
        {
            rebootRecommended = false;
            LogHeader("Uninstall");

            InstallState state = LoadState();
            List<string> klidsToRemove = FindInstalledKlids(state);

            if (klidsToRemove.Count == 0)
            {
                Log("No registered kbdbsti.dll keyboard layouts were found in the registry.");
            }
            else
            {
                foreach (string klid in klidsToRemove)
                {
                    string tipString = LanguageHex + ":" + klid;
                    Log("Removing input profile " + tipString + " via InstallLayoutOrTip...");
                    bool removedTip = InstallLayoutOrTip(tipString, ILOT_UNINSTALL);
                    if (!removedTip)
                    {
                        InstallLayoutOrTipUserReg(null, null, null, tipString, ILOT_UNINSTALL);
                    }

                    DeleteKeyboardLayoutRegistryKey(klid);
                    Log("Removed registry entry for KLID " + klid + ".");
                }
            }

            string sys32Dll = Path.Combine(GetNativeSystem32Path(), DllFileName);
            if (DeleteFileOrScheduleReboot(sys32Dll))
            {
                rebootRecommended = true;
            }

            string sysWow64 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SysWOW64");
            string wow64Dll = Path.Combine(sysWow64, DllFileName);
            if (File.Exists(wow64Dll))
            {
                if (DeleteFileOrScheduleReboot(wow64Dll))
                {
                    rebootRecommended = true;
                }
            }

            UnregisterUninstaller();
            Log("Removed Windows Installed Apps entry.");

            try
            {
                if (File.Exists(StateFilePath))
                {
                    File.Delete(StateFilePath);
                }
            }
            catch
            {
            }

            if (rebootRecommended)
            {
                Log("Note: kbdbsti.dll is currently loaded by an open application and has been scheduled for deletion on next restart.");
            }

            Log("Uninstall completed. Log saved to " + LogFilePath);
            return true;
        }

        private string GetNativeSystem32Path()
        {
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
            {
                string sysnative = Path.Combine(winDir, "Sysnative");
                if (Directory.Exists(sysnative))
                {
                    return sysnative;
                }
            }
            return Path.Combine(winDir, "System32");
        }

        private void ExtractResourceToSystemPath(string resourceName, string destinationPath)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    throw new FileNotFoundException("Embedded keyboard layout resource not found: " + resourceName);
                }

                byte[] payload;
                using (MemoryStream ms = new MemoryStream())
                {
                    stream.CopyTo(ms);
                    payload = ms.ToArray();
                }

                // If existing DLL is locked in-use during an upgrade, move it aside and schedule cleanup on reboot
                if (File.Exists(destinationPath))
                {
                    try
                    {
                        byte[] existing = File.ReadAllBytes(destinationPath);
                        if (ByteArraysEqual(existing, payload))
                        {
                            return; // Identical DLL already in place
                        }
                    }
                    catch
                    {
                    }

                    try
                    {
                        File.WriteAllBytes(destinationPath, payload);
                        return;
                    }
                    catch (IOException)
                    {
                        string oldPath = destinationPath + ".old." + Guid.NewGuid().ToString("N").Substring(0, 8);
                        if (!MoveFileEx(destinationPath, oldPath, MOVEFILE_REPLACE_EXISTING))
                        {
                            throw;
                        }
                        MoveFileEx(oldPath, null, MOVEFILE_DELAY_UNTIL_REBOOT);
                        Log("Previous DLL was in use; moved aside and scheduled cleanup on next restart.");
                    }
                }

                File.WriteAllBytes(destinationPath, payload);
            }
        }

        private static bool ByteArraysEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        private void AllocateOrReuseKlid(out string klid, out string layoutId)
        {
            HashSet<string> usedKlids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> usedLayoutIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (RegistryKey layoutsKey = baseKey.OpenSubKey(KeyboardLayoutsRegPath, false))
            {
                if (layoutsKey != null)
                {
                    foreach (string sub in layoutsKey.GetSubKeyNames())
                    {
                        usedKlids.Add(sub);
                        using (RegistryKey k = layoutsKey.OpenSubKey(sub, false))
                        {
                            if (k == null) continue;
                            string lid = k.GetValue("Layout Id") as string;
                            if (!string.IsNullOrEmpty(lid))
                            {
                                usedLayoutIds.Add(lid);
                            }

                            string file = k.GetValue("Layout File") as string;
                            if (string.Equals(file, DllFileName, StringComparison.OrdinalIgnoreCase) &&
                                sub.EndsWith(LanguageHex, StringComparison.OrdinalIgnoreCase))
                            {
                                klid = sub.ToLowerInvariant();
                                layoutId = !string.IsNullOrEmpty(lid) ? lid.ToLowerInvariant() : AllocateFreeLayoutId(usedLayoutIds);
                                return;
                            }
                        }
                    }
                }
            }

            klid = null;
            for (int i = 0; i <= 0xFF; i++)
            {
                string candidate = string.Format(CultureInfo.InvariantCulture, "a0{0:x2}{1}", i, LanguageHex);
                if (!usedKlids.Contains(candidate))
                {
                    klid = candidate;
                    break;
                }
            }

            if (klid == null)
            {
                throw new InvalidOperationException("No free custom KLID slot (a0000845..a0ff0845) is available.");
            }

            layoutId = AllocateFreeLayoutId(usedLayoutIds);
        }

        private static string AllocateFreeLayoutId(HashSet<string> usedLayoutIds)
        {
            for (int id = 0x00C0; id <= 0xFFFF; id++)
            {
                string candidate = string.Format(CultureInfo.InvariantCulture, "{0:x4}", id);
                if (!usedLayoutIds.Contains(candidate))
                {
                    return candidate;
                }
            }
            throw new InvalidOperationException("No free keyboard Layout Id slot is available.");
        }

        private void RegisterKeyboardLayoutInRegistry(string klid, string layoutId)
        {
            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (RegistryKey key = baseKey.CreateSubKey(KeyboardLayoutsRegPath + "\\" + klid))
            {
                if (key == null)
                {
                    throw new InvalidOperationException("Failed to create Keyboard Layouts registry key for " + klid);
                }

                key.SetValue("Layout File", DllFileName, RegistryValueKind.String);
                key.SetValue("Layout Text", LayoutDisplayName, RegistryValueKind.String);
                key.SetValue("Layout Display Name", LayoutDisplayName, RegistryValueKind.String);
                key.SetValue("Layout Id", layoutId, RegistryValueKind.String);
            }
        }

        private List<string> FindInstalledKlids(InstallState state)
        {
            HashSet<string> found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (state != null && !string.IsNullOrEmpty(state.Klid))
            {
                found.Add(state.Klid.ToLowerInvariant());
            }

            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (RegistryKey layoutsKey = baseKey.OpenSubKey(KeyboardLayoutsRegPath, false))
            {
                if (layoutsKey != null)
                {
                    foreach (string sub in layoutsKey.GetSubKeyNames())
                    {
                        using (RegistryKey k = layoutsKey.OpenSubKey(sub, false))
                        {
                            if (k == null) continue;
                            string file = k.GetValue("Layout File") as string;
                            if (string.Equals(file, DllFileName, StringComparison.OrdinalIgnoreCase))
                            {
                                found.Add(sub.ToLowerInvariant());
                            }
                        }
                    }
                }
            }

            return new List<string>(found);
        }

        private void DeleteKeyboardLayoutRegistryKey(string klid)
        {
            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (RegistryKey layoutsKey = baseKey.OpenSubKey(KeyboardLayoutsRegPath, true))
            {
                if (layoutsKey != null)
                {
                    layoutsKey.DeleteSubKeyTree(klid, false);
                }
            }
        }

        private bool DeleteFileOrScheduleReboot(string path)
        {
            if (!File.Exists(path)) return false;
            try
            {
                File.Delete(path);
                Log("Deleted " + path);
                return false;
            }
            catch (Exception)
            {
                MoveFileEx(path, null, MOVEFILE_DELAY_UNTIL_REBOOT);
                Log("Scheduled deletion on restart for locked file: " + path);
                return true;
            }
        }

        private void RegisterUninstaller()
        {
            Directory.CreateDirectory(DataDir);
            string currentExe = Process.GetCurrentProcess().MainModule.FileName;
            if (!string.Equals(Path.GetFullPath(currentExe), Path.GetFullPath(InstalledExePath), StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    File.Copy(currentExe, InstalledExePath, true);
                }
                catch
                {
                }
            }

            string targetExe = File.Exists(InstalledExePath) ? InstalledExePath : currentExe;

            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (RegistryKey key = baseKey.CreateSubKey(UninstallRegPath))
            {
                if (key == null) return;
                key.SetValue("DisplayName", ProductDisplayName, RegistryValueKind.String);
                key.SetValue("DisplayVersion", AppVersion, RegistryValueKind.String);
                key.SetValue("Publisher", Publisher, RegistryValueKind.String);
                key.SetValue("URLInfoAbout", ProjectUrl, RegistryValueKind.String);
                key.SetValue("DisplayIcon", targetExe + ",0", RegistryValueKind.String);
                key.SetValue("UninstallString", "\"" + targetExe + "\" /uninstall-ui", RegistryValueKind.String);
                key.SetValue("QuietUninstallString", "\"" + targetExe + "\" /uninstall", RegistryValueKind.String);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", 256, RegistryValueKind.DWord);
            }
        }

        private void UnregisterUninstaller()
        {
            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            {
                baseKey.DeleteSubKeyTree(UninstallRegPath, false);
            }
        }

        private static void SaveState(InstallState state)
        {
            Directory.CreateDirectory(DataDir);
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(InstallState));
            using (FileStream fs = File.Create(StateFilePath))
            {
                ser.WriteObject(fs, state);
            }
        }

        private static InstallState LoadState()
        {
            if (!File.Exists(StateFilePath)) return null;
            try
            {
                DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(InstallState));
                using (FileStream fs = File.OpenRead(StateFilePath))
                {
                    return ser.ReadObject(fs) as InstallState;
                }
            }
            catch
            {
                return null;
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool IsWow64Process2(IntPtr hProcess, out ushort pProcessMachine, out ushort pNativeMachine);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileEx(string lpExistingFileName, string lpNewFileName, uint dwFlags);

        [DllImport("input.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool InstallLayoutOrTip(string psz, uint dwFlags);

        [DllImport("input.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool InstallLayoutOrTipUserReg(
            string pszUserReg,
            string pszSystemReg,
            string pszSoftwareReg,
            string psz,
            uint dwFlags);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd,
            uint msg,
            UIntPtr wParam,
            string lParam,
            uint fuFlags,
            uint uTimeout,
            out UIntPtr lpdwResult);

        private void EnablePerWindowInputMethod()
        {
            const string desktopKeyPath = @"Control Panel\Desktop";
            const string valueName = "UserPreferencesMask";
            const int perThreadInputFlag = 0x80;

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(desktopKeyPath, writable: true))
                {
                    if (key == null) return;

                    object raw = key.GetValue(valueName);
                    int mask = 0;

                    if (raw is int intVal)
                    {
                        mask = intVal;
                    }
                    else if (raw is byte[] bytes && bytes.Length > 0)
                    {
                        for (int i = 0; i < Math.Min(bytes.Length, 4); i++)
                        {
                            mask |= bytes[i] << (8 * i);
                        }
                    }

                    int updatedMask = mask | perThreadInputFlag;
                    if (updatedMask != mask)
                    {
                        key.SetValue(valueName, updatedMask, RegistryValueKind.DWord);
                    }
                }

                SendMessageTimeout(
                    new IntPtr(0xFFFF),
                    0x001A, // WM_SETTINGCHANGE
                    UIntPtr.Zero,
                    desktopKeyPath,
                    0x0002, // SMTO_ABORTIFHUNG
                    1000,
                    out _);
            }
            catch (Exception ex)
            {
                Log("Could not update per-window input method setting: " + ex.Message);
            }
        }
    }
}
