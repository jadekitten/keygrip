[CmdletBinding()]
param(
    [switch]$SkipTests,
    [switch]$SkipPublish,
    [string]$PackageSource = '',
    [string]$PackagesCache = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$version = '1.2.1'
$runtimeVersion = '8.0.19'
$project = Join-Path $root 'src\KeyGrip.App\KeyGrip.App.csproj'
$testProject = Join-Path $root 'tests\KeyGrip.Tests\KeyGrip.Tests.csproj'
$testsDll = Join-Path $root 'tests\KeyGrip.Tests\bin\Release\net8.0-windows\KeyGrip.Tests.dll'
$appExe = Join-Path $root 'src\KeyGrip.App\bin\Release\net8.0-windows\KeyGrip.exe'

function Invoke-Native {
    param(
        [Parameter(Mandatory)] [string] $Label,
        [Parameter(Mandatory)] [string] $FileName,
        [Parameter(Mandatory)] [string[]] $Arguments
    )

    Write-Host ""
    Write-Host "== $Label ==" -ForegroundColor Cyan
    & $FileName @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Label failed with exit code $LASTEXITCODE"
    }
}

Push-Location $root
try {
    $common = @('--nologo', '-v:minimal', '-p:NuGetAudit=false')
    Invoke-Native -Label 'Build app' -FileName 'dotnet' -Arguments (@('build', $project, '-c', 'Release') + $common)
    Invoke-Native -Label 'Build tests' -FileName 'dotnet' -Arguments (@('build', $testProject, '-c', 'Release') + $common)

    if (-not $SkipTests) {
        Invoke-Native -Label 'Core and ViGEm/XInput self-tests' -FileName 'dotnet' -Arguments @($testsDll, 'selftest')
        Invoke-Native -Label 'App end-to-end test' -FileName 'dotnet' -Arguments @(
            $testsDll, 'e2e', $appExe, (Join-Path $root 'artifacts\e2e')
        )
    }

    if ($SkipPublish) {
        Write-Host ""
        Write-Host "Build and checks finished (publish skipped)." -ForegroundColor Green
        return
    }

    $publishDir = Join-Path $root 'artifacts\publish\win-x64'
    if (Test-Path -LiteralPath $publishDir) {
        Remove-Item -LiteralPath $publishDir -Recurse -Force
    }

    $publishArguments = @(
        'publish', $project,
        '-c', 'Release',
        '-r', 'win-x64',
        '--self-contained', 'true',
        "-p:RuntimeFrameworkVersion=$runtimeVersion",
        '-p:PublishSingleFile=true',
        '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:EnableCompressionInSingleFile=true',
        '-p:DebugType=None',
        '-p:DebugSymbols=false',
        '-p:NuGetAudit=false',
        '-o', $publishDir
    )

    if ([string]::IsNullOrWhiteSpace($PackageSource)) {
        Invoke-Native -Label 'Publish self-contained win-x64 exe' -FileName 'dotnet' -Arguments ($publishArguments + @('--nologo', '-v:minimal'))
    }
    else {
        # Optional offline path: restore the runtime packs and ViGEm client from a local
        # NuGet folder feed, using a package cache inside the writable workspace.
        $sourceFull = (Resolve-Path -LiteralPath $PackageSource).Path
        if ([string]::IsNullOrWhiteSpace($PackagesCache)) {
            $PackagesCache = Join-Path $root 'artifacts\nuget-cache'
        }
        $cacheFull = [IO.Path]::GetFullPath($PackagesCache)
        if (-not (Test-Path -LiteralPath $cacheFull)) {
            New-Item -ItemType Directory -Path $cacheFull -Force | Out-Null
        }

        $oldPackages = $env:NUGET_PACKAGES
        try {
            $env:NUGET_PACKAGES = $cacheFull
            Invoke-Native -Label 'Restore publish runtime packs from local feed' -FileName 'dotnet' -Arguments @(
                'restore', $project,
                '-r', 'win-x64',
                "-p:RuntimeFrameworkVersion=$runtimeVersion",
                '--source', $sourceFull,
                '--packages', $cacheFull,
                '--nologo', '-v:minimal'
            )
            Invoke-Native -Label 'Publish self-contained win-x64 exe' -FileName 'dotnet' -Arguments ($publishArguments + @('--no-restore', '--nologo', '-v:minimal'))
        }
        finally {
            $env:NUGET_PACKAGES = $oldPackages
        }
    }

    $publishedExe = Join-Path $publishDir 'KeyGrip.exe'
    if (-not (Test-Path -LiteralPath $publishedExe)) {
        throw "Publish finished without creating $publishedExe"
    }

    $rootResolved = (Resolve-Path -LiteralPath $root).Path
    $dist = Join-Path $root 'dist'
    if (Test-Path -LiteralPath $dist) {
        $distParent = (Resolve-Path -LiteralPath (Split-Path -Parent $dist)).Path
        if ($distParent -ne $rootResolved -or (Split-Path -Leaf $dist) -ne 'dist') {
            throw "Refusing to replace unexpected dist path: $dist"
        }

        Remove-Item -LiteralPath $dist -Recurse -Force
    }

    New-Item -ItemType Directory -Path $dist -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $dist 'docs') -Force | Out-Null
    Copy-Item -LiteralPath $publishedExe -Destination (Join-Path $dist 'KeyGrip.exe')

    if (-not $SkipTests) {
        Invoke-Native -Label 'Published exe end-to-end test' -FileName 'dotnet' -Arguments @(
            $testsDll, 'e2e', (Join-Path $dist 'KeyGrip.exe'), (Join-Path $root 'artifacts\e2e-published')
        )
        Invoke-Native -Label 'Published exe showcase screenshot' -FileName 'dotnet' -Arguments @(
            $testsDll, 'screenshot', (Join-Path $dist 'KeyGrip.exe'),
            (Join-Path $root 'artifacts\screenshot-published'),
            (Join-Path $root 'docs\screenshot.png')
        )
        Invoke-Native -Label 'Published exe Help Center screenshot' -FileName 'dotnet' -Arguments @(
            $testsDll, 'helpshot', (Join-Path $dist 'KeyGrip.exe'),
            (Join-Path $root 'artifacts\screenshot-published'),
            (Join-Path $root 'docs\help-screenshot.png'),
            'overview'
        )
    }

    Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination (Join-Path $dist 'README.md')
    Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $dist 'LICENSE')
    Copy-Item -LiteralPath (Join-Path $root 'THIRD-PARTY-NOTICES.md') -Destination (Join-Path $dist 'THIRD-PARTY-NOTICES.md')
    Copy-Item -LiteralPath (Join-Path $root 'CHANGELOG.md') -Destination (Join-Path $dist 'CHANGELOG.md')
    Copy-Item -LiteralPath (Join-Path $root 'docs\DEVELOPMENT.md') -Destination (Join-Path $dist 'docs\DEVELOPMENT.md')
    Copy-Item -LiteralPath (Join-Path $root 'docs\HELP.md') -Destination (Join-Path $dist 'docs\HELP.md')
    Copy-Item -LiteralPath (Join-Path $root 'docs\screenshot.png') -Destination (Join-Path $dist 'docs\screenshot.png')
    Copy-Item -LiteralPath (Join-Path $root 'docs\help-screenshot.png') -Destination (Join-Path $dist 'docs\help-screenshot.png')

    $stageRoot = Join-Path $root 'artifacts\package'
    if (Test-Path -LiteralPath $stageRoot) {
        Remove-Item -LiteralPath $stageRoot -Recurse -Force
    }

    $stage = Join-Path $stageRoot "KeyGrip-$version"
    New-Item -ItemType Directory -Path (Join-Path $stage 'docs') -Force | Out-Null
    Copy-Item -Path (Join-Path $dist '*') -Destination $stage -Recurse -Force

    $zipPath = Join-Path $dist "KeyGrip-$version-win-x64.zip"
    if (Test-Path -LiteralPath $zipPath) {
        Remove-Item -LiteralPath $zipPath -Force
    }

    Compress-Archive -Path $stage -DestinationPath $zipPath -CompressionLevel Optimal

    $checksums = foreach ($file in @('KeyGrip.exe', "KeyGrip-$version-win-x64.zip")) {
        $hash = (Get-FileHash -LiteralPath (Join-Path $dist $file) -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $file"
    }
    Set-Content -LiteralPath (Join-Path $dist 'SHA256SUMS.txt') -Value $checksums -Encoding ASCII

    Write-Host ""
    Write-Host "Done." -ForegroundColor Green
    Write-Host "Portable exe : $(Join-Path $dist 'KeyGrip.exe')"
    Write-Host "Release zip  : $zipPath"
    Get-ChildItem -LiteralPath $dist | Select-Object Name, Length
}
finally {
    Pop-Location
}
