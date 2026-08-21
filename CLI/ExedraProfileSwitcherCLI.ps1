# Exedra Profile Switcher CLI - PowerShell Edition
# Unofficial fan-made utility for switching local Magia Exedra Global/Japan profiles.
# Requires Windows PowerShell 5.1+ or PowerShell 7+. No external modules required.

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$AppName = 'Exedra Profile Switcher CLI'
$AppVersion = '0.1.0-alpha'

$SteamUri = 'steam://rungameid/2987800'
$MutexName = 'Local\ExedraProfileSwitcher.SingleInstance'

$RegionUnknown = 'Unknown'
$RegionGlobal = 'Global'
$RegionJapan = 'Japan'
$RegionPendingGlobal = 'PendingGlobal'
$RegionPendingJapan = 'PendingJapan'

$RootPath = Join-Path $env:USERPROFILE 'AppData\LocalLow\Aniplex'
$ConfigDir = Join-Path $env:LOCALAPPDATA 'ExedraProfileSwitcher'
$StatePath = Join-Path $ConfigDir 'active_profile.txt'
$ReminderPath = Join-Path $ConfigDir 'show_account_link_warning.txt'
$LogDir = Join-Path $ConfigDir 'Logs'

$ActivePath = Join-Path $RootPath 'MadokaExedra'
$GlobalPath = Join-Path $RootPath 'MadokaExedra_GLOBAL'
$JapanPath = Join-Path $RootPath 'MadokaExedra_JP'


function Write-AppLog {
    param([Parameter(Mandatory = $true)][string]$Message)

    try {
        New-Item -ItemType Directory -Path $LogDir -Force | Out-Null
        $logPath = Join-Path $LogDir ((Get-Date).ToString('yyyy-MM-dd') + '.log')
        $line = '[{0}] [CLI/PowerShell] {1}' -f (Get-Date).ToString('HH:mm:ss'), $Message
        Add-Content -LiteralPath $logPath -Value $line -Encoding UTF8
    }
    catch {
        # Logging must never break profile operations.
    }
}


function Test-GameRunning {
    $process = Get-Process -Name 'MadokaExedra' -ErrorAction SilentlyContinue | Select-Object -First 1
    return ($null -ne $process)
}


function Get-SavedRegion {
    if (-not (Test-Path -LiteralPath $StatePath -PathType Leaf)) {
        return $RegionUnknown
    }

    try {
        $value = (Get-Content -LiteralPath $StatePath -Raw).Trim()
        if ($value -in @(
            $RegionUnknown,
            $RegionGlobal,
            $RegionJapan,
            $RegionPendingGlobal,
            $RegionPendingJapan
        )) {
            return $value
        }
    }
    catch {
    }

    return $RegionUnknown
}


function Set-SavedRegion {
    param([Parameter(Mandatory = $true)][string]$Region)

    if ($Region -notin @(
        $RegionUnknown,
        $RegionGlobal,
        $RegionJapan,
        $RegionPendingGlobal,
        $RegionPendingJapan
    )) {
        throw "Invalid profile state: $Region"
    }

    New-Item -ItemType Directory -Path $ConfigDir -Force | Out-Null
    Set-Content -LiteralPath $StatePath -Value $Region -Encoding UTF8
}


function Get-AccountReminderEnabled {
    if (-not (Test-Path -LiteralPath $ReminderPath -PathType Leaf)) {
        return $true
    }

    try {
        $value = (Get-Content -LiteralPath $ReminderPath -Raw).Trim()
        if ($value -ieq 'True') { return $true }
        if ($value -ieq 'False') { return $false }
    }
    catch {
    }

    return $true
}


function Set-AccountReminderEnabled {
    param([Parameter(Mandatory = $true)][bool]$Enabled)

    New-Item -ItemType Directory -Path $ConfigDir -Force | Out-Null
    if ($Enabled) {
        Set-Content -LiteralPath $ReminderPath -Value 'True' -Encoding UTF8
    }
    else {
        Set-Content -LiteralPath $ReminderPath -Value 'False' -Encoding UTF8
    }
}


function Test-PendingRegion {
    param([Parameter(Mandatory = $true)][string]$Region)
    return ($Region -eq $RegionPendingGlobal -or $Region -eq $RegionPendingJapan)
}


function Get-PendingRegionFor {
    param([Parameter(Mandatory = $true)][string]$Region)

    if ($Region -eq $RegionGlobal) { return $RegionPendingGlobal }
    if ($Region -eq $RegionJapan) { return $RegionPendingJapan }

    throw 'Only Global or Japan can become pending.'
}


function Get-ConfirmedRegionFromPending {
    param([Parameter(Mandatory = $true)][string]$Region)

    if ($Region -eq $RegionPendingGlobal) { return $RegionGlobal }
    if ($Region -eq $RegionPendingJapan) { return $RegionJapan }

    throw 'Region is not pending.'
}


function Get-OppositeRegion {
    param([Parameter(Mandatory = $true)][string]$Region)

    if ($Region -eq $RegionGlobal -or $Region -eq $RegionPendingGlobal) {
        return $RegionJapan
    }

    if ($Region -eq $RegionJapan -or $Region -eq $RegionPendingJapan) {
        return $RegionGlobal
    }

    return $RegionUnknown
}


function Get-ParkedPath {
    param([Parameter(Mandatory = $true)][string]$Region)

    if ($Region -eq $RegionGlobal) { return $GlobalPath }
    if ($Region -eq $RegionJapan) { return $JapanPath }

    throw 'Parked path exists only for Global/Japan.'
}


function Test-DirectoryEmpty {
    param([Parameter(Mandatory = $true)][string]$Path)

    if (-not (Test-Path -LiteralPath $Path -PathType Container)) {
        return $false
    }

    $item = Get-ChildItem -LiteralPath $Path -Force -ErrorAction Stop | Select-Object -First 1
    return ($null -eq $item)
}


function Move-SafeDirectory {
    param(
        [Parameter(Mandatory = $true)][string]$Source,
        [Parameter(Mandatory = $true)][string]$Destination
    )

    if (-not (Test-Path -LiteralPath $Source -PathType Container)) {
        throw "Source profile folder does not exist: $Source"
    }

    if (Test-Path -LiteralPath $Destination) {
        throw "Destination already exists: $Destination"
    }

    Move-Item -LiteralPath $Source -Destination $Destination -ErrorAction Stop
}


function Get-UniqueUnconfirmedPath {
    param([Parameter(Mandatory = $true)][string]$Target)

    if ($Target -eq $RegionGlobal) {
        $suffix = 'GLOBAL'
    }
    else {
        $suffix = 'JP'
    }

    $base = Join-Path $RootPath "MadokaExedra_UNCONFIRMED_$suffix"
    if (-not (Test-Path -LiteralPath $base)) {
        return $base
    }

    $index = 2
    while ($true) {
        $candidate = Join-Path $RootPath "MadokaExedra_UNCONFIRMED_${suffix}_$index"
        if (-not (Test-Path -LiteralPath $candidate)) {
            return $candidate
        }
        $index++
    }
}


function New-Result {
    param(
        [Parameter(Mandatory = $true)][bool]$Success,
        [Parameter(Mandatory = $true)][bool]$CreatedNewProfile,
        [Parameter(Mandatory = $true)][string]$Message
    )

    return [PSCustomObject]@{
        Success = $Success
        CreatedNewProfile = $CreatedNewProfile
        Message = $Message
    }
}


function Start-FreshProfileSetup {
    param([Parameter(Mandatory = $true)][string]$Target)

    if ($Target -notin @($RegionGlobal, $RegionJapan)) {
        return New-Result $false $false 'Invalid target server.'
    }

    if (Test-Path -LiteralPath $ActivePath -PathType Container) {
        return New-Result $false $false 'An active profile already exists.'
    }

    if ((Test-Path -LiteralPath $GlobalPath -PathType Container) -or
        (Test-Path -LiteralPath $JapanPath -PathType Container)) {
        return New-Result $false $false 'A saved profile already exists. Activate it before creating another profile.'
    }

    try {
        New-Item -ItemType Directory -Path $RootPath -Force | Out-Null
        New-Item -ItemType Directory -Path $ActivePath | Out-Null
        Set-SavedRegion (Get-PendingRegionFor $Target)

        Write-AppLog "Fresh profile setup started: $Target."
        return New-Result $true $true "A clean $Target profile folder was prepared. Launch the game, initialize it, close the game, then confirm setup."
    }
    catch {
        try {
            if ((Test-Path -LiteralPath $ActivePath -PathType Container) -and
                (Test-DirectoryEmpty $ActivePath)) {
                Remove-Item -LiteralPath $ActivePath -Force
            }
        }
        catch {
        }

        Write-AppLog "Fresh profile setup failed: $($_.Exception.Message)"
        return New-Result $false $false "Could not prepare the profile: $($_.Exception.Message)"
    }
}


function Activate-ParkedProfile {
    param([Parameter(Mandatory = $true)][string]$Target)

    if ($Target -notin @($RegionGlobal, $RegionJapan)) {
        return New-Result $false $false 'Invalid target server.'
    }

    if (Test-Path -LiteralPath $ActivePath -PathType Container) {
        return New-Result $false $false 'An active profile already exists.'
    }

    $source = Get-ParkedPath $Target
    if (-not (Test-Path -LiteralPath $source -PathType Container)) {
        return New-Result $false $false "No saved $Target profile was found."
    }

    try {
        Move-SafeDirectory $source $ActivePath
        Set-SavedRegion $Target
        Write-AppLog "Parked profile activated: $Target."
        return New-Result $true $false "$Target profile activated."
    }
    catch {
        try {
            if ((Test-Path -LiteralPath $ActivePath -PathType Container) -and
                -not (Test-Path -LiteralPath $source)) {
                Move-SafeDirectory $ActivePath $source
            }
        }
        catch {
        }

        Write-AppLog "Parked profile activation failed: $($_.Exception.Message)"
        return New-Result $false $false "Could not activate $Target`: $($_.Exception.Message)"
    }
}


function Switch-Profile {
    param([Parameter(Mandatory = $true)][string]$Target)

    if ($Target -notin @($RegionGlobal, $RegionJapan)) {
        return New-Result $false $false 'Invalid target server.'
    }

    $current = Get-SavedRegion

    if (Test-PendingRegion $current) {
        return New-Result $false $false 'Finish or cancel the pending profile setup first.'
    }

    if (-not (Test-Path -LiteralPath $ActivePath -PathType Container)) {
        $targetPath = Get-ParkedPath $Target

        if (Test-Path -LiteralPath $targetPath -PathType Container) {
            return Activate-ParkedProfile $Target
        }

        $anyParked =
            (Test-Path -LiteralPath $GlobalPath -PathType Container) -or
            (Test-Path -LiteralPath $JapanPath -PathType Container)

        if (-not $anyParked) {
            return Start-FreshProfileSetup $Target
        }

        return New-Result $false $false 'No active profile exists. Activate the existing saved profile first.'
    }

    if ($current -eq $RegionUnknown) {
        return New-Result $false $false 'Identify the active profile before switching.'
    }

    if ($current -eq $Target) {
        return New-Result $true $false "$Target is already the active profile."
    }

    $currentParked = Get-ParkedPath $current
    $targetParked = Get-ParkedPath $Target

    if (Test-Path -LiteralPath $currentParked) {
        return New-Result $false $false "Cannot safely park the active $current profile because $([System.IO.Path]::GetFileName($currentParked)) already exists."
    }

    $parkedCurrent = $false
    $restoredTarget = $false
    $createdPending = $false

    try {
        New-Item -ItemType Directory -Path $RootPath -Force | Out-Null

        Move-SafeDirectory $ActivePath $currentParked
        $parkedCurrent = $true

        if (Test-Path -LiteralPath $targetParked -PathType Container) {
            Move-SafeDirectory $targetParked $ActivePath
            $restoredTarget = $true
            Set-SavedRegion $Target

            Write-AppLog "Profile switched: $current -> $Target."
            return New-Result $true $false "Switched to $Target."
        }

        New-Item -ItemType Directory -Path $ActivePath | Out-Null
        $createdPending = $true
        Set-SavedRegion (Get-PendingRegionFor $Target)

        Write-AppLog "Profile switch created pending target: $current -> $Target."
        return New-Result $true $true "No saved $Target profile existed, so a clean profile was prepared. Initialize it in-game and confirm setup."
    }
    catch {
        $originalError = $_.Exception.Message

        try {
            if ($restoredTarget -and
                (Test-Path -LiteralPath $ActivePath -PathType Container) -and
                -not (Test-Path -LiteralPath $targetParked)) {
                Move-SafeDirectory $ActivePath $targetParked
            }
            elseif ($createdPending -and
                    (Test-Path -LiteralPath $ActivePath -PathType Container) -and
                    (Test-DirectoryEmpty $ActivePath)) {
                Remove-Item -LiteralPath $ActivePath -Force
            }

            if ($parkedCurrent -and
                (Test-Path -LiteralPath $currentParked -PathType Container) -and
                -not (Test-Path -LiteralPath $ActivePath)) {
                Move-SafeDirectory $currentParked $ActivePath
            }

            Set-SavedRegion $current
        }
        catch {
            Write-AppLog "Rollback also failed: $($_.Exception.Message)"
        }

        Write-AppLog "Profile switch failed: $originalError"
        return New-Result $false $false "Profile switch failed: $originalError"
    }
}


function Confirm-PendingProfile {
    $current = Get-SavedRegion

    if (-not (Test-PendingRegion $current)) {
        return New-Result $false $false 'There is no pending profile setup.'
    }

    if (-not (Test-Path -LiteralPath $ActivePath -PathType Container)) {
        return New-Result $false $false 'The pending active profile folder is missing.'
    }

    $confirmed = Get-ConfirmedRegionFromPending $current

    try {
        Set-SavedRegion $confirmed
        Write-AppLog "Pending profile confirmed: $confirmed."
        return New-Result $true $false "$confirmed profile setup confirmed."
    }
    catch {
        Write-AppLog "Pending confirmation failed: $($_.Exception.Message)"
        return New-Result $false $false "Could not confirm setup: $($_.Exception.Message)"
    }
}


function Cancel-PendingProfile {
    $current = Get-SavedRegion

    if (-not (Test-PendingRegion $current)) {
        return New-Result $false $false 'There is no pending profile setup.'
    }

    $target = Get-ConfirmedRegionFromPending $current
    $previous = Get-OppositeRegion $current
    $backupPath = $null

    try {
        if (Test-Path -LiteralPath $ActivePath -PathType Container) {
            if (Test-DirectoryEmpty $ActivePath) {
                Remove-Item -LiteralPath $ActivePath -Force
            }
            else {
                $backupPath = Get-UniqueUnconfirmedPath $target
                Move-SafeDirectory $ActivePath $backupPath
            }
        }

        $previousPath = Get-ParkedPath $previous

        if ((Test-Path -LiteralPath $previousPath -PathType Container) -and
            -not (Test-Path -LiteralPath $ActivePath)) {
            Move-SafeDirectory $previousPath $ActivePath
            Set-SavedRegion $previous

            Write-AppLog "Pending $target setup cancelled; restored $previous. Unconfirmed backup: $backupPath"

            $message = "Cancelled $target setup and restored $previous."
            if ($null -ne $backupPath) {
                $message += " The unconfirmed profile was preserved as $([System.IO.Path]::GetFileName($backupPath))."
            }

            return New-Result $true $false $message
        }

        Set-SavedRegion $RegionUnknown
        Write-AppLog "Pending $target setup cancelled; no previous parked profile was available. Unconfirmed backup: $backupPath"

        $message = "Cancelled $target setup."
        if ($null -ne $backupPath) {
            $message += " The unconfirmed profile was preserved as $([System.IO.Path]::GetFileName($backupPath))."
        }

        return New-Result $true $false $message
    }
    catch {
        Write-AppLog "Pending cancellation failed: $($_.Exception.Message)"
        return New-Result $false $false "Could not safely cancel the pending setup: $($_.Exception.Message)"
    }
}


function Reidentify-Profile {
    param([Parameter(Mandatory = $true)][string]$Target)

    if ($Target -notin @($RegionGlobal, $RegionJapan)) {
        return New-Result $false $false 'Invalid target server.'
    }

    if (-not (Test-Path -LiteralPath $ActivePath -PathType Container)) {
        return New-Result $false $false 'No active profile exists.'
    }

    $current = Get-SavedRegion

    if (Test-PendingRegion $current) {
        return New-Result $false $false 'Finish or cancel the pending setup first.'
    }

    $targetParked = Get-ParkedPath $Target
    if (Test-Path -LiteralPath $targetParked) {
        return New-Result $false $false "Cannot identify the active profile as $Target`: a parked $Target profile already exists."
    }

    try {
        Set-SavedRegion $Target
        Write-AppLog "Active profile re-identified: $current -> $Target."
        return New-Result $true $false "Active profile identified as $Target."
    }
    catch {
        Write-AppLog "Re-identification failed: $($_.Exception.Message)"
        return New-Result $false $false "Could not update identification: $($_.Exception.Message)"
    }
}


function Start-MagiaExedra {
    if (Test-GameRunning) {
        return New-Result $false $false 'Magia Exedra is already running.'
    }

    try {
        Start-Process $SteamUri | Out-Null
        Write-AppLog 'Steam launch requested.'
        return New-Result $true $false 'Launch request sent to Steam.'
    }
    catch {
        Write-AppLog "Steam launch failed: $($_.Exception.Message)"
        return New-Result $false $false "Could not open Steam: $($_.Exception.Message)"
    }
}


function Open-AppFolder {
    param([Parameter(Mandatory = $true)][string]$Path)

    try {
        New-Item -ItemType Directory -Path $Path -Force | Out-Null
        Start-Process explorer.exe -ArgumentList @("`"$Path`"") | Out-Null
        return New-Result $true $false "Opened: $Path"
    }
    catch {
        Write-AppLog "Could not open path $Path`: $($_.Exception.Message)"
        return New-Result $false $false "Could not open folder: $($_.Exception.Message)"
    }
}


function Write-Result {
    param([Parameter(Mandatory = $true)]$Result)

    if ($Result.Success) {
        Write-Host "`n[OK] $($Result.Message)" -ForegroundColor Green
    }
    else {
        Write-Host "`n[!] $($Result.Message)" -ForegroundColor Red
    }
}


function Wait-ForEnter {
    [void](Read-Host "`nPress Enter to continue")
}


function Get-ProfileLabel {
    param([Parameter(Mandatory = $true)][string]$Region)

    switch ($Region) {
        $RegionGlobal { return 'Global' }
        $RegionJapan { return 'Japan' }
        $RegionPendingGlobal { return 'Global (setup pending)' }
        $RegionPendingJapan { return 'Japan (setup pending)' }
        default { return 'Not identified' }
    }
}


function Show-Header {
    $current = Get-SavedRegion

    if (Test-GameRunning) {
        $gameStatus = 'RUNNING - profile operations locked'
    }
    else {
        $gameStatus = 'Not running'
    }

    Write-Host ('=' * 64) -ForegroundColor DarkGray
    Write-Host "  $AppName  v$AppVersion" -ForegroundColor Cyan
    Write-Host ('=' * 64) -ForegroundColor DarkGray
    Write-Host ('Current profile : ' + (Get-ProfileLabel $current))
    Write-Host "Game status     : $gameStatus"

    $global = if (Test-Path -LiteralPath $GlobalPath -PathType Container) { 'Yes' } else { 'No' }
    $japan = if (Test-Path -LiteralPath $JapanPath -PathType Container) { 'Yes' } else { 'No' }

    Write-Host "Saved profiles  : Global=$global | Japan=$japan"
    Write-Host ('-' * 64) -ForegroundColor DarkGray
}


function Read-ServerChoice {
    param([string]$Prompt = 'Choose server')

    Write-Host "`n$Prompt`:"
    Write-Host '  [1] Global'
    Write-Host '  [2] Japan'
    Write-Host '  [0] Cancel'

    $choice = Read-Host '>'

    if ($choice -eq '1') { return $RegionGlobal }
    if ($choice -eq '2') { return $RegionJapan }

    return $RegionUnknown
}


function Test-ActualServerSwitch {
    param([Parameter(Mandatory = $true)][string]$Target)

    $current = Get-SavedRegion

    return (
        (Test-Path -LiteralPath $ActivePath -PathType Container) -and
        ($current -in @($RegionGlobal, $RegionJapan)) -and
        ($Target -in @($RegionGlobal, $RegionJapan)) -and
        ($current -ne $Target)
    )
}


function Confirm-AccountLinkReminder {
    if (-not (Get-AccountReminderEnabled)) {
        return $true
    }

    Write-Host "`n[!] BEFORE SWITCHING SERVERS" -ForegroundColor Yellow
    Write-Host '    Remember to link your account so you do not lose access to progress.'
    Write-Host '    [C] Continue'
    Write-Host "    [D] Continue and don't show this popup again"
    Write-Host '    [X] Cancel'

    while ($true) {
        $choice = (Read-Host '>').Trim().ToLowerInvariant()

        if ($choice -in @('c', 'continue')) {
            return $true
        }

        if ($choice -in @('d', 'dont')) {
            try {
                Set-AccountReminderEnabled $false
                Write-AppLog 'Account link reminder disabled from PowerShell CLI.'
            }
            catch {
                Write-Host "[!] Could not save reminder preference: $($_.Exception.Message)" -ForegroundColor Yellow
            }

            return $true
        }

        if ($choice -in @('x', 'cancel', '0')) {
            return $false
        }
    }
}


function Invoke-TargetProfile {
    param([Parameter(Mandatory = $true)][string]$Target)

    if (Test-GameRunning) {
        Write-Result (New-Result $false $false 'Close Magia Exedra before modifying profiles.')
        return
    }

    if ((Test-ActualServerSwitch $Target) -and -not (Confirm-AccountLinkReminder)) {
        Write-Host "`nSwitch cancelled."
        return
    }

    $result = Switch-Profile $Target
    Write-Result $result

    if ($result.Success -and $result.CreatedNewProfile) {
        Write-Host "`nNext:"
        Write-Host '  1. Launch Magia Exedra.'
        Write-Host '  2. Initialize the requested server/profile.'
        Write-Host '  3. Close Magia Exedra.'
        Write-Host "  4. Return here and choose 'Finish / cancel pending setup'."

        $answer = (Read-Host "`nLaunch via Steam now? [y/N]").Trim().ToLowerInvariant()
        if ($answer -eq 'y') {
            Write-Result (Start-MagiaExedra)
        }
    }
}


function Resolve-PendingSetup {
    $current = Get-SavedRegion

    if (-not (Test-PendingRegion $current)) {
        Write-Host "`n[!] There is no pending profile setup." -ForegroundColor Yellow
        return
    }

    while ($true) {
        Clear-Host
        Show-Header

        Write-Host 'PENDING PROFILE SETUP' -ForegroundColor Yellow
        Write-Host '  [1] Launch Magia Exedra via Steam'
        Write-Host '  [2] Confirm setup'
        Write-Host '  [3] Cancel setup'
        Write-Host '  [0] Back'

        $choice = Read-Host '>'

        if ($choice -eq '0') {
            return
        }

        if ($choice -eq '1') {
            Write-Result (Start-MagiaExedra)
            Wait-ForEnter
            continue
        }

        if (($choice -eq '2' -or $choice -eq '3') -and (Test-GameRunning)) {
            Write-Result (New-Result $false $false 'Close Magia Exedra before confirming or cancelling setup.')
            Wait-ForEnter
            continue
        }

        if ($choice -eq '2') {
            Write-Result (Confirm-PendingProfile)
            Wait-ForEnter
            return
        }

        if ($choice -eq '3') {
            Write-Host "`nCancelling never deletes a non-empty unconfirmed profile." -ForegroundColor Yellow
            Write-Host 'It will be preserved with an UNCONFIRMED name.'

            $answer = (Read-Host 'Cancel this setup? [y/N]').Trim().ToLowerInvariant()
            if ($answer -eq 'y') {
                Write-Result (Cancel-PendingProfile)
                Wait-ForEnter
                return
            }
        }
    }
}


function Invoke-Reidentify {
    if (Test-GameRunning) {
        Write-Result (New-Result $false $false 'Close Magia Exedra before changing identification.')
        return
    }

    $target = Read-ServerChoice 'Identify the active profile as'
    if ($target -eq $RegionUnknown) {
        return
    }

    Write-Result (Reidentify-Profile $target)
}


function Show-ProfileInformation {
    Write-Host "`nPROFILE INFORMATION" -ForegroundColor Cyan
    Write-Host "  Root              : $RootPath"
    Write-Host "  Active            : $ActivePath"
    Write-Host "  Global parked     : $GlobalPath"
    Write-Host "  Japan parked      : $JapanPath"
    Write-Host "  State file        : $StatePath"
    Write-Host "  Logs              : $LogDir"
    Write-Host "  Saved state       : $(Get-SavedRegion)"

    if (Get-AccountReminderEnabled) {
        Write-Host '  Account reminder  : Enabled'
    }
    else {
        Write-Host '  Account reminder  : Disabled'
    }
}



function Show-StartupNotice {
    Clear-Host

    Write-Host ('=' * 64) -ForegroundColor DarkGray
    Write-Host "  $AppName  v$AppVersion" -ForegroundColor Cyan
    Write-Host ('=' * 64) -ForegroundColor DarkGray
    Write-Host ''

    Write-Host 'IMPORTANT INFORMATION' -ForegroundColor Yellow
    Write-Host ''
    Write-Host 'This is an unofficial fan-made utility for switching between'
    Write-Host 'local Magia Exedra Global and Japan profiles.'
    Write-Host ''

    Write-Host 'HOW IT WORKS' -ForegroundColor Cyan
    Write-Host '  - It manages folders under:'
    Write-Host '    %USERPROFILE%\AppData\LocalLow\Aniplex'
    Write-Host '  - It switches profiles by safely renaming/moving the'
    Write-Host '    MadokaExedra profile folder.'
    Write-Host '  - Existing profile folders are never intentionally overwritten.'
    Write-Host ''

    Write-Host 'WHAT IT DOES NOT DO' -ForegroundColor Cyan
    Write-Host '  - It does not edit the contents of your save/profile files.'
    Write-Host '  - It does not inject code into Magia Exedra.'
    Write-Host '  - It does not modify the game executable.'
    Write-Host '  - It does not bypass authentication, networking, anti-cheat,'
    Write-Host '    or server systems.'
    Write-Host '  - It does not upload or transmit your account/profile data.'
    Write-Host ''

    Write-Host 'SAFETY' -ForegroundColor Cyan
    Write-Host '  - Always close Magia Exedra before switching profiles.'
    Write-Host '  - Link your account before switching servers.'
    Write-Host '  - Do not manually rename/delete profile folders while a switch'
    Write-Host '    or setup is in progress.'
    Write-Host '  - Backups are recommended when experimenting with local files.'
    Write-Host ''

    Write-Host 'CREDITS' -ForegroundColor Cyan
    Write-Host '  Created by EmiiBytee.'
    Write-Host '  PowerShell edition uses only built-in Windows/PowerShell features.'
    Write-Host ''

    Write-Host 'UNOFFICIAL PROJECT NOTICE' -ForegroundColor Cyan
    Write-Host '  Not affiliated with, endorsed by, or sponsored by Aniplex or'
    Write-Host '  the developers/publishers of Magia Exedra.'
    Write-Host ''

    [void](Read-Host 'Press Enter to continue')
}

function Invoke-StartupCheck {
    $current = Get-SavedRegion

    if ((Test-Path -LiteralPath $ActivePath -PathType Container) -and
        $current -eq $RegionUnknown) {
        Clear-Host
        Show-Header

        Write-Host 'An existing MadokaExedra profile was found, but its server is unknown.'
        $target = Read-ServerChoice 'Which server does the active profile belong to?'

        if ($target -ne $RegionUnknown) {
            Write-Result (Reidentify-Profile $target)
            Wait-ForEnter
        }

        return
    }

    $globalExists = Test-Path -LiteralPath $GlobalPath -PathType Container
    $japanExists = Test-Path -LiteralPath $JapanPath -PathType Container

    if (-not (Test-Path -LiteralPath $ActivePath -PathType Container) -and
        ($globalExists -or $japanExists)) {
        Clear-Host
        Show-Header

        Write-Host 'Saved profile data exists, but no active MadokaExedra folder is present.'

        if ($globalExists -and -not $japanExists) {
            $answer = (Read-Host "`nActivate the saved Global profile now? [Y/n]").Trim().ToLowerInvariant()
            if ($answer -in @('', 'y', 'yes')) {
                Write-Result (Activate-ParkedProfile $RegionGlobal)
                Wait-ForEnter
            }
            return
        }

        if ($japanExists -and -not $globalExists) {
            $answer = (Read-Host "`nActivate the saved Japan profile now? [Y/n]").Trim().ToLowerInvariant()
            if ($answer -in @('', 'y', 'yes')) {
                Write-Result (Activate-ParkedProfile $RegionJapan)
                Wait-ForEnter
            }
            return
        }

        $target = Read-ServerChoice 'Which saved profile should be activated?'
        if ($target -ne $RegionUnknown) {
            Write-Result (Activate-ParkedProfile $target)
            Wait-ForEnter
        }
    }
}


function Main {
    New-Item -ItemType Directory -Path $RootPath -Force | Out-Null

    Write-AppLog "Application started. Version $AppVersion."
    Show-StartupNotice
    Invoke-StartupCheck

    while ($true) {
        Clear-Host
        Show-Header

        Write-Host '[1] Use / switch to Global'
        Write-Host '[2] Use / switch to Japan'
        Write-Host '[3] Launch Magia Exedra'
        Write-Host '[4] Re-identify active profile'
        Write-Host '[5] Finish / cancel pending setup'
        Write-Host '[6] Show profile information'
        Write-Host '[7] Open profile folder'
        Write-Host '[8] Open logs folder'
        Write-Host '[9] Toggle account link reminder'
        Write-Host '[0] Exit'

        $choice = Read-Host "`n>"

        switch ($choice) {
            '0' {
                Write-AppLog 'Application closed.'
                return
            }

            '1' {
                Invoke-TargetProfile $RegionGlobal
                Wait-ForEnter
            }

            '2' {
                Invoke-TargetProfile $RegionJapan
                Wait-ForEnter
            }

            '3' {
                Write-Result (Start-MagiaExedra)
                Wait-ForEnter
            }

            '4' {
                Invoke-Reidentify
                Wait-ForEnter
            }

            '5' {
                Resolve-PendingSetup
            }

            '6' {
                Show-ProfileInformation
                Wait-ForEnter
            }

            '7' {
                Write-Result (Open-AppFolder $RootPath)
                Wait-ForEnter
            }

            '8' {
                Write-Result (Open-AppFolder $LogDir)
                Wait-ForEnter
            }

            '9' {
                $newValue = -not (Get-AccountReminderEnabled)

                try {
                    Set-AccountReminderEnabled $newValue

                    if ($newValue) {
                        Write-AppLog 'Account link reminder enabled from PowerShell CLI.'
                        Write-Host "`n[OK] Account link reminder is now enabled." -ForegroundColor Green
                    }
                    else {
                        Write-AppLog 'Account link reminder disabled from PowerShell CLI.'
                        Write-Host "`n[OK] Account link reminder is now disabled." -ForegroundColor Green
                    }
                }
                catch {
                    Write-Host "`n[!] Could not save preference: $($_.Exception.Message)" -ForegroundColor Red
                }

                Wait-ForEnter
            }
        }
    }
}


# Use the SAME mutex as the WinUI app so both frontends cannot operate at once.
$mutex = New-Object System.Threading.Mutex($false, $MutexName)
$ownsMutex = $false

try {
    try {
        $ownsMutex = $mutex.WaitOne(0, $false)
    }
    catch [System.Threading.AbandonedMutexException] {
        $ownsMutex = $true
    }

    if (-not $ownsMutex) {
        Write-Host 'Exedra Profile Switcher is already running.' -ForegroundColor Yellow
        exit 1
    }

    Main
}
finally {
    if ($ownsMutex) {
        try {
            $mutex.ReleaseMutex()
        }
        catch {
        }
    }

    $mutex.Dispose()
}
