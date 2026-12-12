param([switch]$Launch)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (-not [Environment]::Is64BitOperatingSystem -or $env:OS -ne 'Windows_NT') { throw 'Windows x64 required' }
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw "Install .NET 8 x64 SDK: https://dotnet.microsoft.com/download/dotnet/8.0" }
    $sdks = & dotnet --list-sdks
    if (-not ($sdks -match '^8[.]0[.]')) { throw 'Install the .NET 8 x64 SDK from https://dotnet.microsoft.com/download/dotnet/8.0 and run START-ARCHIVAR.cmd again.' }
    $dataPath = Join-Path $env:LOCALAPPDATA 'STERNENWERK/ARCHIVAR'
    if (Test-Path -LiteralPath $dataPath) {
        $backup = Join-Path $env:LOCALAPPDATA ('STERNENWERK/ARCHIVAR-backups/' + [DateTime]::Now.ToString('yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,6))
        New-Item -ItemType Directory -Force -Path $backup | Out-Null
        Get-ChildItem -LiteralPath $dataPath -Force | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $backup -Recurse -Force }
        Write-Host "Private backup: $backup"
    }
    dotnet run --project Tests/Tests.csproj -c Release
    if ($LASTEXITCODE) { throw 'Mock tests failed' }
    $stage = Join-Path ([IO.Path]::GetTempPath()) ('archivar-' + [guid]::NewGuid())
    dotnet publish App/App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o $stage
    if ($LASTEXITCODE) { throw 'Publish failed' }
    $exe = Join-Path $stage 'ARCHIVAR.exe'
    $smoke = Start-Process -FilePath $exe -ArgumentList '--self-test' -Wait -PassThru
    if ($smoke.ExitCode -ne 0) { throw "Windows self-test failed ($($smoke.ExitCode))" }
    $out = New-Item -ItemType Directory -Force -Path (Join-Path 'dist' ('AR03-' + [guid]::NewGuid().ToString('N').Substring(0,8)))
    Copy-Item $exe (Join-Path $out 'ARCHIVAR.exe') -Force
    Copy-Item README.md,UPDATE.md,LICENSES.md $stage
    Compress-Archive -Path "$stage/*" -DestinationPath (Join-Path $out 'ARCHIVAR-AR03-win-x64.zip') -Force
    Remove-Item -LiteralPath $stage -Recurse -Force
    Get-FileHash (Join-Path $out 'ARCHIVAR.exe'),(Join-Path $out 'ARCHIVAR-AR03-win-x64.zip') | ForEach-Object { $_.Hash + '  ' + [IO.Path]::GetFileName($_.Path) } | Set-Content (Join-Path $out 'SHA256SUMS.txt') -Encoding ascii
    Write-Host "Portable release: $out"
    if ($Launch) { Start-Process -FilePath (Join-Path $out "ARCHIVAR.exe") }
} finally { Pop-Location }
