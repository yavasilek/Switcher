param([switch]$Installed)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$publish = Join-Path $root 'publish\win-x64'
$install = Join-Path $env:LOCALAPPDATA 'Programs\Switcher'
$expected = [version]([xml](Get-Content -Raw -LiteralPath "$root\Switcher.csproj")).Project.PropertyGroup.Version
$exe = if ($Installed) { "$install\Switcher.exe" } else { "$publish\Switcher.exe" }

function Assert-PlainPath($path) {
    while ($path) {
        if ((Get-Item -Force -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Refusing linked path: $path"
        }
        $path = Split-Path -Parent $path
    }
}

function Remove-GeneratedTree($parent, $name) {
    $path = Join-Path $parent $name
    if (!(Test-Path -LiteralPath $path -PathType Container)) { return }
    Assert-PlainPath $path
    $resolved = (Get-Item -LiteralPath $path -Force).FullName
    if ((Split-Path -Parent $resolved) -ne (Get-Item -LiteralPath $parent -Force).FullName -or
        (Get-ChildItem -Force -LiteralPath $resolved -Recurse -Attributes ReparsePoint)) {
        throw "Unsafe tree: $resolved"
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}

function Get-AppHash($path) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($path)
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $stream.Dispose(); $sha.Dispose() }
}

function Get-AppVersion($path) {
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($path)
    return [version]"$($info.FileMajorPart).$($info.FileMinorPart).$($info.FileBuildPart)"
}

Assert-PlainPath $exe
if ((Get-AppVersion $exe) -ne $expected) { throw 'Unexpected Switcher version' }
$hash = (Get-AppHash $exe)
$started = [datetime]::UtcNow
$test = Start-Process -FilePath $exe -ArgumentList '--self-test' -WindowStyle Hidden -Wait -PassThru
if ($test.ExitCode -ne 0 -or (Get-AppHash $exe) -ne $hash) {
    throw 'Switcher verification failed. Cleanup skipped.'
}

foreach ($folder in 'bin','obj') {
    Remove-GeneratedTree (Join-Path $root $folder) 'Release'
}
if (!$Installed -and (Test-Path -LiteralPath "$exe.sha256")) {
    Assert-PlainPath "$exe.sha256"
    if ((Get-Content -Raw -LiteralPath "$exe.sha256") -notmatch "^$hash\s+Switcher\.exe\s*$") {
        Remove-Item -LiteralPath "$exe.sha256"
    }
}
if ($env:GITHUB_ACTIONS -eq 'true') { return }

if (Test-Path -LiteralPath "$install\Switcher.exe") {
    Assert-PlainPath "$install\Switcher.exe"
    $runningVersion = Get-AppVersion "$install\Switcher.exe"
    foreach ($file in Get-ChildItem -LiteralPath $install -File) {
        if ($file.Name -match '^Switcher\.exe\.backup-(?:local-)?v(\d+\.\d+\.\d+)(?:\.0)?(?:-\d{8}-\d{4,6})?$' -and
            [version]$Matches[1] -lt $runningVersion) {
            Assert-PlainPath $file.FullName
            Remove-Item -LiteralPath $file.FullName
        }
    }
}

$temp = (Get-Item -LiteralPath $env:TEMP).FullName
foreach ($name in 'Switcher.selftest.log','switcher-embedded-icon.png') {
    $file = Join-Path $temp $name
    if ((Test-Path -LiteralPath $file -PathType Leaf) -and
        (Get-Item -LiteralPath $file).LastWriteTimeUtc -lt $started) {
        Assert-PlainPath $file
        Remove-Item -LiteralPath $file
    }
}
foreach ($dir in Get-ChildItem -LiteralPath $temp -Directory -Filter 'switcher-*') {
    if ($dir.Name -notmatch '^switcher-(?:release-)?v(\d+)-[a-f0-9]{32}$') { continue }
    $digits = $Matches[1]
    Assert-PlainPath $dir.FullName
    $files = @(Get-ChildItem -LiteralPath $dir.FullName -Force)
    if ($files | Where-Object { $_.PSIsContainer -or $_.Name -notin 'Switcher.exe','Switcher.exe.sha256' }) { continue }
    $copy = Join-Path $dir.FullName 'Switcher.exe'
    if (!(Test-Path -LiteralPath $copy)) { continue }
    Assert-PlainPath $copy
    $version = Get-AppVersion $copy
    if ($digits -eq ($version.ToString() -replace '\.','') -and
        ($version -lt $expected -or ($Installed -and (Get-AppHash $copy) -eq $hash))) {
        Remove-GeneratedTree $temp $dir.Name
    }
}
if ($Installed -and (Test-Path -LiteralPath "$publish\Switcher.exe")) {
    Assert-PlainPath "$publish\Switcher.exe"
    $previous = Get-AppVersion "$publish\Switcher.exe"
    if ($previous -lt $expected -or ($previous -eq $expected -and
        (Get-AppHash "$publish\Switcher.exe") -eq $hash)) {
        Remove-Item -LiteralPath "$publish\Switcher.exe"
        if (Test-Path -LiteralPath "$publish\Switcher.exe.sha256") {
            Assert-PlainPath "$publish\Switcher.exe.sha256"
            Remove-Item -LiteralPath "$publish\Switcher.exe.sha256"
        }
    }
}
