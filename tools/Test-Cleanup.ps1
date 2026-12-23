# Run after publishing to publish\win-x64.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$box = Join-Path $env:TEMP ('SwitcherTest-' + [guid]::NewGuid().ToString('N'))
$original = $env:TEMP, $env:LOCALAPPDATA, $env:GITHUB_ACTIONS
function Check-File($name, $present) {
    if ((Test-Path -LiteralPath "$box\$name") -ne $present) { throw "Unexpected state: $name" }
}
New-Item -ItemType Directory -Path $box | Out-Null
try {
    $env:TEMP = $env:LOCALAPPDATA = $box
    $env:GITHUB_ACTIONS = 'false'
    $version = ([xml](Get-Content -Raw "$root\Switcher.csproj")).Project.PropertyGroup.Version
    $stage = "switcher-v$($version.Replace('.',''))-$([guid]::NewGuid().ToString('N'))"
    foreach ($dir in 'tools','publish\win-x64','Programs\Switcher','bin\Release','obj\Release',$stage) {
        New-Item -ItemType Directory -Path "$box\$dir" | Out-Null
    }
    Copy-Item "$PSScriptRoot\Clear-SwitcherBuilds.ps1" "$box\tools"
    Copy-Item "$root\Switcher.csproj" $box
    $scriptPath = "$box\tools\Clear-SwitcherBuilds.ps1"
    $backup = 'Programs\Switcher\Switcher.exe.backup-v0.0.1.0'
    'backup' | Set-Content "$box\$backup"
    'old' | Set-Content "$box\Switcher.selftest.log"
    'settings' | Set-Content "$box\Programs\Switcher\settings.json"
    'invalid' | Set-Content "$box\publish\win-x64\Switcher.exe"
    $failed = $false
    try { & $scriptPath } catch { $failed = $true }
    if (!$failed) { throw 'Accepted invalid publication' }
    Check-File 'bin\Release' $true
    Check-File $backup $true
    Check-File 'Switcher.selftest.log' $true
    foreach ($dir in 'publish\win-x64','Programs\Switcher',$stage) {
        Copy-Item "$root\publish\win-x64\Switcher.exe" "$box\$dir"
    }
    & $scriptPath
    Check-File 'bin\Release' $false
    Check-File 'obj\Release' $false
    Check-File $backup $false
    Check-File 'Switcher.selftest.log' $false
    Check-File 'publish\win-x64\Switcher.exe' $true
    'keep' | Set-Content "$box\$stage\other.txt"
    & $scriptPath -Installed
    Check-File "$stage\other.txt" $true
    Remove-Item -LiteralPath "$box\$stage\other.txt"
    & $scriptPath -Installed
    Check-File $stage $false
    Check-File 'publish\win-x64\Switcher.exe' $false
    Check-File 'Programs\Switcher\Switcher.exe' $true
    Check-File 'Programs\Switcher\settings.json' $true
    'Cleanup checks passed'
} finally {
    $env:TEMP, $env:LOCALAPPDATA, $env:GITHUB_ACTIONS = $original
    if ((Resolve-Path -LiteralPath $box).Path -eq $box -and (Split-Path -Leaf $box) -match '^SwitcherTest-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $box -Recurse -Force
    }
}
