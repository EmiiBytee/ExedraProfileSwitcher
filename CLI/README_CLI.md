# Exedra Profile Switcher CLI

**Version:** `0.1.0-alpha`  
**Author:** EmiiBytee  
**Platform:** Windows

A lightweight, unofficial command-line utility for switching between local **Magia Exedra Global and Japan profiles** on the same Windows installation.

This repository/bundle includes two CLI implementations:

- `ExedraProfileSwitcherCLI.py` — Python edition
- `ExedraProfileSwitcherCLI.ps1` — PowerShell edition
- `Run-ExedraProfileSwitcherCLI.cmd` — double-click launcher for the PowerShell edition

No installation is required.

---

## What the program does

Exedra Profile Switcher works with the local Magia Exedra profile folders located under:

```text
%USERPROFILE%\AppData\LocalLow\Aniplex
```

The active game folder is:

```text
MadokaExedra
```

The switcher parks inactive profiles as:

```text
MadokaExedra_GLOBAL
MadokaExedra_JP
```

It switches profiles by safely renaming/moving these folders.

The CLI also stores its own small state/configuration files under:

```text
%LOCALAPPDATA%\ExedraProfileSwitcher
```

This is the same state location used by the GUI edition.

---

## What the program does NOT do

Exedra Profile Switcher:

- does **not** modify the contents of your save/profile files;
- does **not** inject code into Magia Exedra;
- does **not** modify the game executable;
- does **not** bypass authentication, networking, anti-cheat, or server systems;
- does **not** upload or transmit your account/profile data;
- does **not** intentionally overwrite existing profile folders.

The profile folders are treated as black boxes.

---

## Important safety notes

Before switching profiles:

1. **Close Magia Exedra completely.**
2. **Link your Magia Exedra account** so your progress can be recovered if necessary.
3. Do not manually rename/delete the profile folders while a switch or new-profile setup is in progress.
4. Keeping a backup of important local game data is always recommended when experimenting with local files.

The program blocks profile operations while `MadokaExedra.exe` is running.

If a newly created profile setup is cancelled after the game has already written data into it, the CLI preserves that folder under an `UNCONFIRMED` name instead of deleting it.

---

## Python edition

### Requirements

- Windows
- Python 3

No third-party Python packages are required. The script uses only the Python standard library.

### Run

Open a terminal in the bundle folder and use:

```powershell
py .\ExedraProfileSwitcherCLI.py
```

If `py` is unavailable but `python` is in your PATH:

```powershell
python .\ExedraProfileSwitcherCLI.py
```

---

## PowerShell edition

### Requirements

- Windows PowerShell 5.1 or PowerShell 7+

No external PowerShell modules are required.

### Easiest way

Double-click:

```text
Run-ExedraProfileSwitcherCLI.cmd
```

### Run manually

Windows PowerShell:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\ExedraProfileSwitcherCLI.ps1
```

PowerShell 7:

```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File .\ExedraProfileSwitcherCLI.ps1
```

`ExecutionPolicy Bypass` in the included launcher only applies to that PowerShell process. It does not permanently change the machine's execution policy.

---

## Main menu

Both editions provide roughly the same commands:

```text
[1] Use / switch to Global
[2] Use / switch to Japan
[3] Launch Magia Exedra
[4] Re-identify active profile
[5] Finish / cancel pending setup
[6] Show profile information
[7] Open profile folder
[8] Open logs folder
[9] Toggle account link reminder
[0] Exit
```

The application can also detect an existing unidentified profile on first launch and ask whether it belongs to Global or Japan.

---

## New profile setup

If you switch to a server for which no saved local profile exists, the CLI creates a clean active `MadokaExedra` folder and marks the setup as pending.

Then:

1. Launch Magia Exedra.
2. Initialize/login to the intended server.
3. Close the game completely.
4. Return to the CLI.
5. Choose **Finish / cancel pending setup**.
6. Confirm the setup once you know the correct profile was created.

Do not confirm or cancel while the game is running.

---

## GUI compatibility

The CLI and GUI editions intentionally share:

```text
%LOCALAPPDATA%\ExedraProfileSwitcher\active_profile.txt
%LOCALAPPDATA%\ExedraProfileSwitcher\show_account_link_warning.txt
%LOCALAPPDATA%\ExedraProfileSwitcher\Logs\
```

They also use the same Windows mutex:

```text
Local\ExedraProfileSwitcher.SingleInstance
```

This prevents the GUI and CLI from performing profile operations at the same time.

---

## Logs

Operation/error logs are stored in:

```text
%LOCALAPPDATA%\ExedraProfileSwitcher\Logs
```

The logs are intended to contain switcher operations and errors only, not account credentials or save-file contents.

---

## Unofficial project notice

**Exedra Profile Switcher is an unofficial fan-made utility.**

It is not affiliated with, endorsed by, or sponsored by Aniplex or the developers/publishers of Magia Exedra.

Magia Exedra and related names, trademarks, characters, and assets belong to their respective owners.

---

## Credits

### Application

Created by **EmiiBytee**.

### CLI editions

- Python edition — Python standard library only
- PowerShell edition — built-in Windows/PowerShell functionality only

No third-party libraries or visual assets are required by the CLI editions.

---

## Disclaimer

Use the utility at your own discretion.

The switcher is designed around conservative file operations: it avoids overwriting existing profile folders, blocks switching while the game is running, and preserves non-empty unconfirmed profiles when cancelling setup.

Even so, local files can always be affected by unexpected system failures, storage errors, manual changes, or game updates. Keeping account linking enabled and maintaining backups of important data is recommended.
