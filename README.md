<p align="center">
  <img src="assets/icon.png" alt="Bangla (Jatiya) Keyboard Layout Icon" width="128" />
</p>

<h1 align="center">Bangla Jatiya Keyboard Layout for Windows</h1>

<p align="center">
  <strong>English (GB)</strong> | <a href="README_BN.md">বাংলা (Bangla)</a>
</p>

![Bangla Jatiya Keyboard Layout for Windows](assets/layout.png)

---

<p align="center">
  Unicode-compliant <strong>BSTI BDS 1738:2018</strong> Jatiya Bangla keyboard layout by <strong>Ekushey</strong> for <strong>Windows 10</strong> and <strong>Windows 11</strong> <br>runs natively on <strong>x86, x64, and ARM64</strong> platforms with zero background processes.
</p>

---

## Why This Exists

While the official desktop standard published by the Bangladesh Standards and Testing Institution (**BDS 1738:2018**) retained legacy typewriter-era visual typing habits (such as pre-Unicode visual input orders found in Bijoy) and left many elements non-compliant with Unicode, **Ekushey** has adapted it to be fully Unicode-compliant. This implementation strictly adheres to canonical Unicode logical ordering whilst preserving standard key assignments, comprehensive dead-key combinations, and `AltGr` conjunct shortcuts — with native **x86, x64, and ARM64** support and **zero background processes**.

Native Windows kernel-mode keyboard layout DLLs (`kbdbsti.dll`) for **x86, WOW64, x64, and ARM64** are compiled via GitHub Actions and packaged into a small, clean universal installer.

### Highlights

- **Canonical Unicode Compliance:** Modernises the legacy typewriter-style BDS 1738:2018 standard into strict Unicode logical ordering whilst preserving standard key positions and full dead-key (`G` / Virama) compositions, plus additional `AltGr` conjunct shortcuts.
- **100% Native Windows Performance:** Pure `kbd.h` keyboard layout DLL — works across Win32 apps, UWP apps, Office, browsers, Windows Terminal, RDP, UAC prompts, and the Lock Screen with **zero background processes** and **zero TSF overhead**.
- **True ARM64, x64 & x86 Support:** Automatically detects your Windows architecture (`IsWow64Process2`) and installs the exact native `kbdbsti.dll` (plus WOW64 compatibility DLL on 64-bit systems).
- **Zero Keyboard Clutter:** Uses Windows' native `InstallLayoutOrTip` API to add **Bangla (Bangladesh)** (`bn-BD`) with **only `Jatiya BSTI`** attached — no unwanted INSCRIPT keyboard injected, and no changes to your English display language, regional format, or existing keyboards.
- **Standard Windows Indicator:** Uses the native Windows taskbar badge (`বাং`) and switches seamlessly with **`Win + Space`** or **`Alt + Shift`**.
- **Collision-Safe Registration:** Dynamically allocates an unused custom KLID (`a0XX0845`) and unique `Layout Id`, coexisting safely with [`en-BD-windows`](https://github.com/ekushey-org/en-BD-windows) and other custom layouts.
- **Clean Uninstall:** Registers in Windows **Installed Apps** and removes all files and registry entries cleanly.

---

## Installation

1. Download `Bangla-BSTI-Setup.exe` from the [Releases](https://github.com/ekushey-org/bangla-bsti-windows/releases) page.
2. *(Optional)* Verify its SHA-256 checksum against `Bangla-BSTI-Setup.exe.sha256` (see [`CODE_SIGNING_POLICY.md`](CODE_SIGNING_POLICY.md)).
3. Run `Bangla-BSTI-Setup.exe` and click **Install Jatiya BSTI**.
   - If Windows SmartScreen prompts because the release is unsigned, click **More info** → **Run anyway**.
4. Press **`Win + Space`** to switch between English and **Bangla (Bangladesh) — Jatiya BSTI** (`বাং`).

### Silent Command-Line Deployment

```cmd
:: Silent install
Bangla-BSTI-Setup.exe /install

:: Silent uninstall (exit code 3010 indicates a restart is recommended to clear an in-use DLL)
Bangla-BSTI-Setup.exe /uninstall
```

Installation logs are written to:

```text
C:\ProgramData\ekushey.org\BanglaBstiSetup\setup.log
```

---

## BDS 1738:2018 Quick Reference

### Multi-Character Conjuncts & Phalas (`LIGATURE4`)

| Key Combination | Output | Unicode Sequence |
| :--- | :---: | :--- |
| `Shift + A` | রেফ (`র্`) | `U+09B0 + U+09CD` |
| `Z` | র-ফলা (`্র`) | `U+09CD + U+09B0` |
| `Shift + Z` | য-ফলা (`্য`) | `U+09CD + U+09AF` |
| `AltGr + Q` | ঙ্ক | `U+0999 + U+09CD + U+0995` |
| `AltGr + Y` | ঞ্চ | `U+099E + U+09CD + U+099A` |
| `AltGr + U` | ঞ্জ | `U+099E + U+09CD + U+099C` |
| `AltGr + I` | জ্ঞ | `U+099C + U+09CD + U+099E` |
| `AltGr + O` | ঙ্গ | `U+0999 + U+09CD + U+0997` |
| `AltGr + J` | ক্ষ | `U+0995 + U+09CD + U+09B7` |
| `AltGr + V` | ব়্য | `U+09AC + U+09BC + U+09CD + U+09AF` |
| `AltGr + N` | ষ্ণ | `U+09B7 + U+09CD + U+09A3` |
| `AltGr + M` | হ্ম | `U+09B9 + U+09CD + U+09AE` |

> **Tip:** `AltGr` is the **Right Alt** key (or **`Ctrl + Alt`**). Additional `AltGr` keys include `AltGr + [` (ZWNJ), `AltGr + ]` (ZWJ), `AltGr + 6` (`÷`), `AltGr + 8` (`°`), `AltGr + K` (`ৰ`), `AltGr + L` (`ৱ`), `AltGr + C` (`ৗ`), and `AltGr + .` (`়`).

### Virama (`G`) Dead-Key Combinations (`U+09CD`)

Press **`G`** followed by any vowel sign or symbol below to compose independent vowels, historical signs, or mathematical operators. Pressing **`G`** followed by any consonant produces a standard conjunct (`্` + consonant).

| Sequence | Output | Sequence | Output | Sequence | Output |
| :--- | :---: | :--- | :---: | :--- | :---: |
| `G` + `F` (`া`) | আ | `G` + `Shift+G` (`।`) | ॥ | `G` + `1` (`১`) | ৴ |
| `G` + `D` (`ি`) | ই | `G` + `` ` `` (`‘`) | `~` | `G` + `2` (`২`) | ৵ |
| `G` + `Shift+D` (`ী`) | ঈ | `G` + `-` | `÷` | `G` + `3` (`৩`) | ৶ |
| `G` + `S` (`ু`) | উ | `G` + `<` | `≤` | `G` + `4` (`৪`) | ৷ |
| `G` + `Shift+S` (`ূ`) | ঊ | `G` + `>` | `≥` | `G` + `Shift+4` (`৳`) | ৲ |
| `G` + `A` (`ৃ`) | ঋ | `G` + `+` | `≠` | `G` + `5` (`৫`) | ৸ |
| `G` + `C` (`ে`) | এ | `G` + `!` | ঀ | `G` + `6` (`৬`) | ৻ |
| `G` + `Shift+C` (`ৈ`) | ঐ | `G` + `#` | ঽ | `G` + `7` (`৭`) | ৺ |
| `G` + `X` (`ো`) | ও | `G` + `%` | ৄ | `G` + `Shift+7` (`ঁ`) | ৼ |
| `G` + `Shift+X` (`ৌ`) | ঔ | `G` + `Shift+6` (`×`) | ৠ | `G` + `8` (`৮`) | ৡ |
| `G` + `*` | ৣ | `G` + `9` (`৯`) | ঌ | `G` + `(` | ৢ |
| `G` + `0` (`০`) | ৹ | `G` + `)` | ৽ | `G` + consonant | `্` + consonant |

---

## Companion Project

Looking for a clean **English (Bangladesh)** (`en-BD`) regional format on Windows with Bangladeshi Taka (`৳`), Lakh/Crore grouping (`1,00,000`), ISO A4 paper, and metric units? See [`ekushey-org/en-BD-windows`](https://github.com/ekushey-org/en-BD-windows).

---

## Building from Source

All releases are built cleanly in GitHub Actions (`.github/workflows/build.yml`). To build locally on Windows with Visual Studio Build Tools (x86/x64/ARM64), Python 3, and the .NET Framework 4.8 Developer Pack:

```powershell
python scripts/klc_to_c.py layout/Jatiya.klc build/generated --verify
# Then compile kbdbsti.dll for x86, wow64 (/DBUILD_WOW6432), x64, and arm64 as shown in .github/workflows/build.yml
dotnet build src/BanglaBstiSetup/BanglaBstiSetup.csproj -c Release
```

---

## Licence

Released under the [MIT Licence](LICENSE). Adapted for canonical Unicode by [Ekushey](https://ekushey.org) based on **Bangladesh Standards and Testing Institution (BSTI) BDS 1738:2018**.
