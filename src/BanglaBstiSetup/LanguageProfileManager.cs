using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace BanglaBstiSetup
{
    internal static class LanguageProfileManager
    {
        private static string GetNativePowerShellPath()
        {
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string sys = (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess) ? "Sysnative" : "System32";
            return Path.Combine(winDir, sys, "WindowsPowerShell", "v1.0", "powershell.exe");
        }

        private static int RunPowerShellScript(string scriptContent, Action<string> log)
        {
            string tempScript = Path.Combine(Path.GetTempPath(), "BanglaBstiSetup_" + Guid.NewGuid().ToString("N") + ".ps1");
            try
            {
                File.WriteAllText(tempScript, scriptContent, new UTF8Encoding(true));

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = GetNativePowerShellPath(),
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + tempScript + "\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    CreateNoWindow = true
                };

                using (Process proc = new Process { StartInfo = psi })
                {
                    proc.OutputDataReceived += (s, e) =>
                    {
                        if (!string.IsNullOrWhiteSpace(e.Data) && log != null)
                        {
                            log(e.Data);
                        }
                    };
                    proc.ErrorDataReceived += (s, e) =>
                    {
                        if (!string.IsNullOrWhiteSpace(e.Data) && log != null)
                        {
                            log("[PS] " + e.Data);
                        }
                    };

                    proc.Start();
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                    proc.WaitForExit();
                    return proc.ExitCode;
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(tempScript))
                    {
                        File.Delete(tempScript);
                    }
                }
                catch
                {
                }
            }
        }

        public static void ConfigureBanglaLanguageProfile(string klid, Action<string> log)
        {
            string klidUpper = klid.ToUpperInvariant();
            string targetTip = "0845:" + klidUpper;

            string ps = @"
$ErrorActionPreference = 'Continue'
$ProgressPreference    = 'SilentlyContinue'
$targetTip             = '" + targetTip + @"'
$inscriptTip           = '0845:00000845'
$preloadPath           = 'HKCU:\Keyboard Layout\Preload'
$userProfBnPath        = 'HKCU:\Control Panel\International\User Profile\bn-BD'
$userProfBakBnPath     = 'HKCU:\Control Panel\International\User Profile System Backup\bn-BD'

function Set-LangTips($langObj, [string[]]$tips) {
    $cur = $langObj.InputMethodTips
    if ($null -ne $cur -and ($cur -is [System.Collections.IList]) -and (-not $cur.IsFixedSize) -and (-not ($cur -is [array]))) {
        $cur.Clear()
        foreach ($t in $tips) {
            [void]$cur.Add([string]$t)
        }
    } else {
        $langObj.InputMethodTips = [string[]]$tips
    }
}

try {
    if (-not (Get-Command Get-WinUserLanguageList -ErrorAction SilentlyContinue)) {
        Write-Output 'Note: WinUserLanguageList cmdlets unavailable on this Windows edition; skipping Preferred Languages list update.'
        exit 0
    }

    $rawCurrent = @(Get-WinUserLanguageList)
    $rawBn = @(New-WinUserLanguageList -Language 'bn-BD')

    $sample = $null
    if ($rawCurrent.Count -gt 0 -and $null -ne $rawCurrent[0]) {
        $sample = $rawCurrent[0]
    } elseif ($rawBn.Count -gt 0 -and $null -ne $rawBn[0]) {
        $sample = $rawBn[0]
    }

    if ($null -eq $sample) {
        Write-Output 'Note: Could not instantiate WinUserLanguage object; skipping Preferred Languages list update.'
        exit 0
    }

    $listType = [System.Collections.Generic.List``1].MakeGenericType(@($sample.GetType()))
    $typedList = [Activator]::CreateInstance($listType)
    $foundBnBd = $false

    foreach ($lang in $rawCurrent) {
        if ($null -eq $lang) { continue }
        if ($lang.LanguageTag -ieq 'bn-BD') {
            $foundBnBd = $true
            $keptTips = New-Object 'System.Collections.Generic.List[string]'
            foreach ($tip in @($lang.InputMethodTips)) {
                $t = [string]$tip
                if ([string]::IsNullOrWhiteSpace($t)) { continue }
                # Strip standard Bangla INSCRIPT and any previous kbdbsti.dll custom KLID (a0xx0845)
                if ($t -ieq $inscriptTip) { continue }
                if ($t -match '^0845:a0[0-9a-fA-F]{2}0845$') { continue }
                if (-not $keptTips.Contains($t)) {
                    $keptTips.Add($t)
                }
            }
            $keptTips.Add([string]$targetTip)
            Set-LangTips $lang ($keptTips.ToArray())
        }
        [void]$typedList.Add($lang)
    }

    if (-not $foundBnBd) {
        foreach ($bnLang in $rawBn) {
            if ($null -ne $bnLang) {
                Set-LangTips $bnLang @([string]$targetTip)
                [void]$typedList.Add($bnLang)
            }
        }
    }

    if ($typedList.Count -gt 0) {
        Set-WinUserLanguageList -LanguageList $typedList -Force
    }

    # Purge any phantom Bangla INSCRIPT (00000845) entry from Preload and User Profile
    if (Test-Path $preloadPath) {
        $pObj = Get-ItemProperty -Path $preloadPath -ErrorAction SilentlyContinue
        if ($pObj) {
            $keptPreload = New-Object 'System.Collections.Generic.List[string]'
            $ordered = $pObj.PSObject.Properties |
                Where-Object { $_.Name -match '^[0-9]+$' } |
                Sort-Object { [int]$_.Name }
            foreach ($p in $ordered) {
                $v = ([string]$p.Value).Trim()
                if ($v -ieq '00000845') { continue }
                if (-not [string]::IsNullOrWhiteSpace($v)) {
                    $keptPreload.Add($v)
                }
                Remove-ItemProperty -Path $preloadPath -Name $p.Name -ErrorAction SilentlyContinue
            }
            $idx = 1
            foreach ($v in $keptPreload) {
                Set-ItemProperty -Path $preloadPath -Name ([string]$idx) -Value $v -Force | Out-Null
                $idx++
            }
        }
    }

    foreach ($profKey in @($userProfBnPath, $userProfBakBnPath)) {
        if (Test-Path $profKey) {
            Remove-ItemProperty -Path $profKey -Name $inscriptTip -ErrorAction SilentlyContinue
        }
    }

    Write-Output ('Added Bangla (Bangladesh) [bn-BD] to Preferred Languages with ' + $targetTip + ' (no INSCRIPT; display language untouched).')
} catch {
    Write-Output ('Note: Could not update Preferred Languages list: ' + $_.Exception.Message)
}
";
            RunPowerShellScript(ps, log);
        }

        public static void RemoveBanglaLanguageProfile(List<string> klidsToRemove, Action<string> log)
        {
            if (klidsToRemove == null || klidsToRemove.Count == 0)
            {
                return;
            }

            List<string> tips = new List<string>();
            foreach (string klid in klidsToRemove)
            {
                tips.Add("'0845:" + klid.ToUpperInvariant() + "'");
            }
            string tipsArrayLiteral = "@(" + string.Join(", ", tips) + ")";

            string ps = @"
$ErrorActionPreference = 'Continue'
$ProgressPreference    = 'SilentlyContinue'
$tipsToRemove          = " + tipsArrayLiteral + @"

function Set-LangTips($langObj, [string[]]$tips) {
    $cur = $langObj.InputMethodTips
    if ($null -ne $cur -and ($cur -is [System.Collections.IList]) -and (-not $cur.IsFixedSize) -and (-not ($cur -is [array]))) {
        $cur.Clear()
        foreach ($t in $tips) {
            [void]$cur.Add([string]$t)
        }
    } else {
        $langObj.InputMethodTips = [string[]]$tips
    }
}

try {
    if (-not (Get-Command Get-WinUserLanguageList -ErrorAction SilentlyContinue)) {
        exit 0
    }

    $rawCurrent = @(Get-WinUserLanguageList)
    if ($rawCurrent.Count -eq 0 -or $null -eq $rawCurrent[0]) {
        exit 0
    }

    $listType = [System.Collections.Generic.List``1].MakeGenericType(@($rawCurrent[0].GetType()))
    $typedList = [Activator]::CreateInstance($listType)
    $changed = $false

    foreach ($lang in $rawCurrent) {
        if ($null -eq $lang) { continue }
        if ($lang.LanguageTag -ieq 'bn-BD') {
            $remainingTips = New-Object 'System.Collections.Generic.List[string]'
            foreach ($tip in @($lang.InputMethodTips)) {
                $t = [string]$tip
                if ([string]::IsNullOrWhiteSpace($t)) { continue }
                $isOurs = $false
                foreach ($rem in $tipsToRemove) {
                    if ($t -ieq $rem) { $isOurs = $true; break }
                }
                if (-not $isOurs) {
                    $remainingTips.Add($t)
                } else {
                    $changed = $true
                }
            }

            if ($remainingTips.Count -gt 0) {
                Set-LangTips $lang ($remainingTips.ToArray())
                [void]$typedList.Add($lang)
            } else {
                # Do not keep bn-BD if Jatiya BSTI was its only keyboard layout
                $changed = $true
            }
        } else {
            [void]$typedList.Add($lang)
        }
    }

    if ($changed -and $typedList.Count -gt 0) {
        Set-WinUserLanguageList -LanguageList $typedList -Force
        Write-Output 'Removed Jatiya BSTI / Bangla (Bangladesh) from Preferred Languages.'
    }
} catch {
    Write-Output ('Note: Could not update Preferred Languages list during uninstall: ' + $_.Exception.Message)
}
";
            RunPowerShellScript(ps, log);
        }
    }
}