using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BanglaBstiSetup
{
    internal static class InputMethodSettings
    {
        private const string DesktopKeyPath = @"Control Panel\Desktop";
        private const string ValueName = "UserPreferencesMask";
        private const int PerThreadInputFlag = 0x80; // "Let me set a different input method for each app window"

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd,
            uint msg,
            UIntPtr wParam,
            string lParam,
            uint fuFlags,
            uint uTimeout,
            out UIntPtr lpdwResult);

        public static void EnablePerWindowInputMethod()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(DesktopKeyPath, writable: true))
                {
                    if (key == null)
                    {
                        return;
                    }

                    object raw = key.GetValue(ValueName);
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

                    int updatedMask = mask | PerThreadInputFlag;
                    if (updatedMask != mask)
                    {
                        key.SetValue(ValueName, updatedMask, RegistryValueKind.DWord);
                    }
                }

                // Broadcast WM_SETTINGCHANGE so Explorer / text input services pick up the change
                SendMessageTimeout(
                    new IntPtr(0xFFFF), // HWND_BROADCAST
                    0x001A,             // WM_SETTINGCHANGE
                    UIntPtr.Zero,
                    DesktopKeyPath,
                    0x0002,             // SMTO_ABORTIFHUNG
                    1000,
                    out _);
            }
            catch
            {
                // Avoid failing layout installation if a locked-down environment blocks HKCU edits
            }
        }
    }
}