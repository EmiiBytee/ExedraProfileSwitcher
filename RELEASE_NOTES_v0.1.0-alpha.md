# Exedra Profile Switcher v0.1.0-alpha

First public alpha release.

## Included

- WinUI 3 GUI edition
- Global ↔ Japan local profile switching
- Running-game protection
- Fresh-profile / pending-setup workflow
- Safe cancellation with preservation of non-empty unconfirmed profiles
- Profile re-identification
- Steam launcher
- Logs
- Account-link reminders
- Single-instance protection
- Installer build
- Python CLI edition
- PowerShell CLI edition

## Safety model

The switcher only manages local profile folders while Magia Exedra is closed.

It does not inject into the game, patch memory, modify game binaries, rewrite save contents, intercept network traffic, bypass authentication, or disable anti-cheat.

This is an unofficial project. No third-party tool can guarantee that an account will never be restricted or banned; always follow the game's Terms of Use and keep your account linked.

## Downloads

- `ExedraProfileSwitcher-v0.1.0-alpha-Setup.exe` — GUI installer
- `ExedraProfileSwitcherCLI-v0.1.0-alpha.zip` — Python + PowerShell CLI bundle
