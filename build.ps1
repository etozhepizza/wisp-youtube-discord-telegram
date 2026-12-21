param(
    [switch]$RebuildAssets,
    [switch]$CleanPortable,
    [switch]$PackageZip
)

$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$ZapretRoot = Split-Path -Parent $RootDir
Set-Location $RootDir

$IconPath = Join-Path $RootDir "assets\wisp.ico"
$VectorCsPath = Join-Path $RootDir "src\WispGhostVector.cs"
$AssetScript = Join-Path $RootDir "assets\build_wisp_assets.py"

if ($RebuildAssets -or -not (Test-Path $IconPath) -or -not (Test-Path $VectorCsPath)) {
    Write-Host "Generating WISP assets..."
    python $AssetScript
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to generate WISP assets (exit code $LASTEXITCODE)."
    }
}

$CscPath = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $CscPath)) {
    throw "C# compiler not found at $CscPath"
}

$OutExe = Join-Path $RootDir "WISP.exe"
$ManifestPath = Join-Path $RootDir "app.manifest"
$Sources = Get-ChildItem -Path (Join-Path $RootDir "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

$Args = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/codepage:65001",
    "/utf8output",
    "/win32manifest:$ManifestPath",
    "/win32icon:$IconPath",
    "/r:System.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.IO.Compression.dll",
    "/r:System.IO.Compression.FileSystem.dll",
    "/out:$OutExe"
) + $Sources

Write-Host "Compiling WISP.exe..."
& $CscPath @Args
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$Info = Get-Item $OutExe
Write-Host ("Build succeeded: {0} ({1:N0} bytes)" -f $Info.FullName, $Info.Length)

# Assemble clean standalone WISP personal folder & preserve core/ if loose Flowseal folders were moved
$ReleaseDir = Join-Path $ZapretRoot "WISP"
$ReleaseIniPath = Join-Path $ReleaseDir "wisp.ini"
if (-not (Test-Path $ReleaseDir)) {
    New-Item -ItemType Directory -Path $ReleaseDir | Out-Null
}
if ($CleanPortable -and (Test-Path $ReleaseIniPath)) {
    Remove-Item -Path $ReleaseIniPath -Force
}

try {
    Copy-Item -Path $OutExe -Destination (Join-Path $ReleaseDir "WISP.exe") -Force -ErrorAction Stop
} catch {
    Write-Warning ("Could not overwrite running personal binary {0} ({1}); continuing." -f (Join-Path $ReleaseDir "WISP.exe"), $_.Exception.Message)
}
$LicenseSrc = Join-Path $RootDir "LICENSE"
if (Test-Path $LicenseSrc) {
    Copy-Item -Path $LicenseSrc -Destination (Join-Path $ReleaseDir "LICENSE") -Force
}

$CoreDir = Join-Path $ReleaseDir "core"
if (-not (Test-Path $CoreDir)) {
    New-Item -ItemType Directory -Path $CoreDir | Out-Null
}

$ServiceBat = Join-Path $ZapretRoot "service.bat"
if (Test-Path $ServiceBat) {
    $svcText = Get-Content -Path $ServiceBat -Raw -Encoding UTF8
    if ($svcText -match 'LOCAL_VERSION=([0-9]+(?:\.[0-9]+)*)') {
        [System.IO.File]::WriteAllText((Join-Path $CoreDir "version.txt"), $Matches[1], (New-Object System.Text.UTF8Encoding $false))
    }
}

$UpdaterCs = Join-Path $RootDir "src\WispUpdater.cs"
$AppVersion = "1.0.0"
if (Test-Path $UpdaterCs) {
    $updText = Get-Content -Path $UpdaterCs -Raw -Encoding UTF8
    if ($updText -match 'AppVersion\s*=\s*"([0-9]+(?:\.[0-9]+)*)"') {
        $AppVersion = $Matches[1]
    }
    if ($updText -match 'EmbeddedTgWsVersion\s*=\s*"([0-9]+(?:\.[0-9]+)*)"') {
        [System.IO.File]::WriteAllText((Join-Path $CoreDir "tgws-version.txt"), $Matches[1], (New-Object System.Text.UTF8Encoding $false))
    }
}

foreach ($sub in @("bin", "lists", "lua", "utils")) {
    $srcSub = Join-Path $ZapretRoot $sub
    if (Test-Path $srcSub) {
        $dstSub = Join-Path $CoreDir $sub
        if (Test-Path $dstSub) {
            Remove-Item -Path $dstSub -Recurse -Force
        }
        Copy-Item -Path $srcSub -Destination $dstSub -Recurse -Force
    }
}

$ProfilesDir = Join-Path $CoreDir "profiles"
if (-not (Test-Path $ProfilesDir)) {
    New-Item -ItemType Directory -Path $ProfilesDir | Out-Null
}
$LooseProfiles = Get-ChildItem -Path $ZapretRoot -Filter "general (ALT*).bat" -File -ErrorAction SilentlyContinue
if ($null -ne $LooseProfiles -and $LooseProfiles.Count -gt 0) {
    foreach ($pf in $LooseProfiles) {
        if ($pf.Name -match '^general \(ALT(\d*)\)\.bat$') {
            $num = if ([string]::IsNullOrEmpty($Matches[1])) { 1 } else { [int]$Matches[1] }
            $destName = ("ALT{0:D2}.bat" -f $num)
            Copy-Item -Path $pf.FullName -Destination (Join-Path $ProfilesDir $destName) -Force
        }
    }
}

$Winws2Path = Join-Path $CoreDir "bin\winws2.exe"
if (-not (Test-Path $Winws2Path)) {
    throw "Missing required runtime binary: $Winws2Path"
}
$ProfileCount = (Get-ChildItem -Path $ProfilesDir -Filter "ALT*.bat" -File -ErrorAction SilentlyContinue | Measure-Object).Count
if ($ProfileCount -lt 1) {
    throw "Missing required bypass profiles in: $ProfilesDir"
}

$ReleaseBytes = (Get-ChildItem -Path $ReleaseDir -Recurse -File | Measure-Object -Property Length -Sum).Sum
Write-Host ("WISP personal release ready: {0} ({1:N1} MB, {2} profiles)" -f $ReleaseDir, ($ReleaseBytes / 1MB), $ProfileCount)

if ($PackageZip) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $GithubReleaseRoot = Join-Path $ZapretRoot "WISP-Release"
    if (-not (Test-Path $GithubReleaseRoot)) {
        New-Item -ItemType Directory -Path $GithubReleaseRoot | Out-Null
    }

    $CleanBundleDir = Join-Path $GithubReleaseRoot ("WISP-v{0}" -f $AppVersion)
    if (Test-Path $CleanBundleDir) {
        Remove-Item -Path $CleanBundleDir -Recurse -Force
    }
    Copy-Item -Path $ReleaseDir -Destination $CleanBundleDir -Recurse -Force
    Copy-Item -Path $OutExe -Destination (Join-Path $CleanBundleDir "WISP.exe") -Force

    # Strip personal config and logs from clean GitHub release bundle
    Get-ChildItem -Path $CleanBundleDir -Recurse -File -Include "wisp.ini","*.log" | Remove-Item -Force

    $ZipOut = Join-Path $GithubReleaseRoot ("WISP-v{0}.zip" -f $AppVersion)
    if (Test-Path $ZipOut) { Remove-Item -Path $ZipOut -Force }
    [System.IO.Compression.ZipFile]::CreateFromDirectory($CleanBundleDir, $ZipOut, [System.IO.Compression.CompressionLevel]::Optimal, $false)

    $VerifyZip = [System.IO.Compression.ZipFile]::OpenRead($ZipOut)
    try {
        $Leaked = $VerifyZip.Entries | Where-Object { $_.FullName -match '\.(ini|log|pdb)$' }
        if ($Leaked) {
            throw ("Release ZIP leak check failed: " + ($Leaked.FullName -join ", "))
        }
    } finally {
        $VerifyZip.Dispose()
    }

    $ZipHash = (Get-FileHash -Path $ZipOut -Algorithm SHA256).Hash.ToLowerInvariant()
    $ExeHash = (Get-FileHash -Path (Join-Path $CleanBundleDir "WISP.exe") -Algorithm SHA256).Hash.ToLowerInvariant()
    $SumsText = ("{0}  WISP-v{1}.zip`r`n{2}  WISP-v{1}/WISP.exe`r`n" -f $ZipHash, $AppVersion, $ExeHash)
    [System.IO.File]::WriteAllText((Join-Path $GithubReleaseRoot "SHA256SUMS.txt"), $SumsText, (New-Object System.Text.UTF8Encoding $false))

    $ZipInfo = Get-Item $ZipOut
    Write-Host ("WISP GitHub Release bundle ready: {0}" -f $CleanBundleDir)
    Write-Host ("WISP GitHub Release ZIP ready: {0} ({1:N1} MB)" -f $ZipInfo.FullName, ($ZipInfo.Length / 1MB))
}
