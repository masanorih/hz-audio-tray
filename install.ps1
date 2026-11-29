<#
.SYNOPSIS
Installs or updates HzAudioTray from GitHub Releases.

.DESCRIPTION
Downloads the release zip from GitHub, stops the running HzAudioTray,
copies the files into the install folder and starts it again.

On a new install, the app is registered to start when you sign in.
On an update, an existing startup registration is pointed at the
install folder, and a missing one is left as is.

If the same version is already installed, nothing is downloaded.

This script uses only ASCII characters so that Windows PowerShell 5.1
reads it correctly.

.PARAMETER Version
Version to install, such as 0.2.0 or v0.2.0. Defaults to the latest release.

.PARAMETER InstallDir
Folder to install into. Defaults to %LOCALAPPDATA%\Programs\HzAudioTray.

.PARAMETER NoAutoStart
Do not register or change the startup registration.

.PARAMETER Force
Install even if the same version is already installed.

.EXAMPLE
irm https://raw.githubusercontent.com/masanorih/hz-audio-tray/main/install.ps1 | iex

.EXAMPLE
powershell -ExecutionPolicy Bypass -File .\install.ps1 -Version 0.1.0
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\HzAudioTray'),
    [switch]$NoAutoStart,
    [switch]$Force
)

# Everything runs inside a function so that "irm ... | iex" does not leave
# preference variables changed in the caller's session.
function Install-HzAudioTray {
    param(
        [string]$Version,
        [string]$InstallDir,
        [bool]$NoAutoStart,
        [bool]$Force
    )

    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol =
        [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    $repo = 'masanorih/hz-audio-tray'
    $processName = 'HzAudioTray'
    $runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    $runValue = 'HzAudioTray'
    $exePath = Join-Path $InstallDir 'HzAudioTray.exe'

    # 1. Find the release and its zip.
    if ($Version) {
        $tag = 'v' + $Version.TrimStart('v')
        $apiUrl = "https://api.github.com/repos/$repo/releases/tags/$tag"
    }
    else {
        $apiUrl = "https://api.github.com/repos/$repo/releases/latest"
    }

    Write-Host "Checking $apiUrl"
    $release = Invoke-RestMethod -Uri $apiUrl -Headers @{ Accept = 'application/vnd.github+json' }
    $newVersion = $release.tag_name.TrimStart('v')
    $asset = $release.assets | Where-Object { $_.name -like 'HzAudioTray-*.zip' } | Select-Object -First 1
    if (-not $asset) {
        throw "Release $($release.tag_name) has no HzAudioTray zip."
    }

    # 2. Skip when the same version is already installed.
    $isUpdate = Test-Path -LiteralPath $exePath
    $oldVersion = $null
    if ($isUpdate) {
        # ProductVersion looks like "0.2.0+<commit hash>".
        $oldVersion = ((Get-Item -LiteralPath $exePath).VersionInfo.ProductVersion -split '\+')[0]
    }

    if ($isUpdate -and $oldVersion -eq $newVersion -and -not $Force) {
        Write-Host "HzAudioTray $newVersion is already installed in $InstallDir."
        if (-not (Get-Process -Name $processName -ErrorAction SilentlyContinue)) {
            Start-Process -FilePath $exePath -WorkingDirectory $InstallDir
            Write-Host 'Started HzAudioTray.'
        }
        return
    }

    # 3. Download and extract into a temporary folder.
    $work = Join-Path ([IO.Path]::GetTempPath()) ('HzAudioTray-install-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $work | Out-Null
    try {
        $zipPath = Join-Path $work $asset.name
        Write-Host "Downloading $($asset.browser_download_url)"
        Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $zipPath -UseBasicParsing

        $extracted = Join-Path $work 'files'
        Expand-Archive -LiteralPath $zipPath -DestinationPath $extracted
        if (-not (Test-Path -LiteralPath (Join-Path $extracted 'HzAudioTray.exe'))) {
            throw "$($asset.name) does not contain HzAudioTray.exe."
        }

        # 4. Stop every running copy. The app allows only one instance, so a
        #    copy running from another folder would keep the new one from starting.
        $running = @(Get-Process -Name $processName -ErrorAction SilentlyContinue)
        if ($running.Count -gt 0) {
            Write-Host 'Stopping the running HzAudioTray.'
            $running | Stop-Process -Force
            $running | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue
        }

        # 5. Copy the files. Unblock them so that Windows does not warn about
        #    files downloaded from the internet.
        New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
        Get-ChildItem -LiteralPath $extracted | Copy-Item -Destination $InstallDir -Force
        Get-ChildItem -LiteralPath $InstallDir -File | Unblock-File
    }
    finally {
        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    }

    # 6. Startup registration. Use the same value as the app's own menu item.
    if (-not $NoAutoStart) {
        $current = (Get-ItemProperty -Path $runKey -Name $runValue -ErrorAction SilentlyContinue).$runValue
        if (-not $isUpdate -or $current) {
            $command = '"' + $exePath + '"'
            Set-ItemProperty -Path $runKey -Name $runValue -Value $command
            Write-Host 'HzAudioTray will start when you sign in.'
        }
    }

    # 7. Start the app.
    Start-Process -FilePath $exePath -WorkingDirectory $InstallDir
    if ($isUpdate -and $oldVersion -and $oldVersion -ne $newVersion) {
        Write-Host "Updated HzAudioTray from $oldVersion to $newVersion in $InstallDir."
    }
    else {
        Write-Host "Installed HzAudioTray $newVersion in $InstallDir."
    }
}

Install-HzAudioTray -Version $Version -InstallDir $InstallDir -NoAutoStart:$NoAutoStart -Force:$Force
