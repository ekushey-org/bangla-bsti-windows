# Code Signing Policy

## Current Release Status

Releases of **Bangla BSTI (Jatiya) Keyboard Layout** (`Bangla-BSTI-Setup.exe`) are built automatically from public source code using **GitHub Actions** (`windows-latest`) and are currently **unsigned** while the project establishes open-source community adoption.

Because the executable is unsigned, **Windows Defender SmartScreen** may display a *"Windows protected your PC"* prompt when you first run it.

## How to Verify Your Download

Every official release includes a `Bangla-BSTI-Setup.exe.sha256` checksum file generated directly inside the GitHub Actions build workflow.

1. Download both `Bangla-BSTI-Setup.exe` and `Bangla-BSTI-Setup.exe.sha256` from the official [GitHub Releases](https://github.com/ekushey-org/bangla-bsti-windows/releases) page.
2. Verify the SHA-256 hash in PowerShell or Command Prompt:

```powershell
Get-FileHash .\Bangla-BSTI-Setup.exe -Algorithm SHA256
```

```cmd
certutil -hashfile Bangla-BSTI-Setup.exe SHA256
```

3. Confirm that the output matches the hash published in `Bangla-BSTI-Setup.exe.sha256` and in the public GitHub Actions workflow log for that tag.

## Build Transparency

- **Single source of truth:** All keyboard mappings, dead-key compositions, and ligatures are generated directly from [`layout/Jatiya.klc`](layout/Jatiya.klc) during CI via [`scripts/klc_to_c.py`](scripts/klc_to_c.py).
- **Zero hidden imports:** The CI workflow runs `dumpbin /exports` and `dumpbin /imports` on every native `kbdbsti.dll` (`x86`, `wow64`, `x64`, `ARM64`) to confirm it exports only `KbdLayerDescriptor` and has zero external DLL imports.
- **No telemetry or background services:** The installer writes only the native keyboard DLL, its registry KLID registration, and its Installed Apps uninstaller metadata.

## Future Code Signing

Once the project qualifies for free open-source code signing (for example through [SignPath Foundation](https://signpath.org/)), official releases will be digitally signed and this policy will be updated with certificate verification details.
