param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[0-9]+\.[0-9]+\.[0-9]+$')]
    [string]$Version,
    [Parameter(Mandatory)]
    [string]$OutputDirectory,
    [string]$InnoCompiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$destination = (New-Item -ItemType Directory -Force -Path $OutputDirectory).FullName
$staging = Join-Path ([IO.Path]::GetTempPath()) ('StudentExamSimulator-' + [guid]::NewGuid())
New-Item -ItemType Directory -Path $staging | Out-Null

try {
    dotnet publish (Join-Path $root 'Student Exam Simulator.csproj') -c Release -r win-x64 --self-contained true "-p:Version=$Version" -o $staging
    if ($LASTEXITCODE) { throw 'Windows publish failed.' }

    $noticeDirectory = New-Item -ItemType Directory -Path (Join-Path $staging 'ThirdPartyNotices')
    $packageRoot = (dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', ''
    if ($LASTEXITCODE) { throw 'Could not resolve the NuGet package cache.' }
    $deps = Get-Content -Raw -LiteralPath (Join-Path $staging 'Student Exam Simulator.deps.json') | ConvertFrom-Json
    foreach ($dependency in $deps.libraries.PSObject.Properties) {
        if ($dependency.Value.type -ne 'package') { continue }
        $package = Join-Path $packageRoot $dependency.Value.path
        $packageName = $dependency.Name.Replace('/', '-')
        $manifest = Get-ChildItem -LiteralPath $package -File -Filter '*.nuspec' | Select-Object -First 1
        if ($manifest) {
            Copy-Item -LiteralPath $manifest.FullName -Destination (Join-Path $noticeDirectory.FullName "$packageName.nuspec")
        }
        $notices = Get-ChildItem -LiteralPath $package -File |
            Where-Object Name -match '^(LICENSE|NOTICE|THIRD[._ -]?PARTY[._ -]?NOTICES|COPYING)([._ -].*)?$'
        foreach ($notice in $notices) {
            Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $noticeDirectory.FullName "$packageName-$($notice.Name)")
        }
    }
    $runtime = ($deps.libraries.PSObject.Properties.Name -match '^runtimepack\.Microsoft\.NETCore\.App\.Runtime\.win-x64/')[0]
    if (!$runtime) { throw 'The .NET runtime version was not found in the published application.' }
    $runtimeVersion = $runtime.Split('/')[1]
    $runtimePath = Join-Path $packageRoot "microsoft.netcore.app.runtime.win-x64/$runtimeVersion"
    foreach ($file in @('LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT')) {
        Copy-Item -LiteralPath (Join-Path $runtimePath $file) -Destination (Join-Path $noticeDirectory.FullName "dotnet-$file")
    }
    Copy-Item -LiteralPath (Join-Path $root 'LICENSE.txt'), (Join-Path $root 'README.md') -Destination $staging
    $samples = New-Item -ItemType Directory -Path (Join-Path $staging 'Samples')
    Copy-Item -LiteralPath (Join-Path $root 'Samples/Student Edition Walkthrough.cesx') -Destination $samples.FullName
    & $InnoCompiler '/Qp' "/DAppVersion=$Version" "/DPayload=$staging" "/DOutputDir=$destination" (Join-Path $root 'installer/StudentExamSimulator.iss')
    if ($LASTEXITCODE) { throw 'Inno Setup compilation failed.' }

    $name = "Student-Exam-Simulator-v$Version-win-x64-setup.exe"
    $artifact = Join-Path $destination $name
    $hash = (Get-FileHash -LiteralPath $artifact -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$artifact.sha256" -Encoding ascii -Value "$hash  $name"
}
finally {
    $resolved = (Resolve-Path -LiteralPath $staging).Path
    $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    if ($resolved.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase)) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
