param(
    [string] $PostgresBin = $env:SUBHUB_POSTGRES_BIN,
    [string] $RuntimePath = (Join-Path $PSScriptRoot 'runtime'),
    [string] $ApiPath = (Join-Path $PSScriptRoot 'publish\api\SubHub.Api.exe'),
    [string] $DesktopPath = (Join-Path $PSScriptRoot 'publish\desktop\SubHub.Desktop.exe'),
    [ValidateRange(1024, 65535)] [int] $ApiPort = 5080,
    [ValidateRange(1024, 65535)] [int] $DatabasePort = 55432,
    [switch] $NoDesktop,
    [switch] $NoBrowser,
    [string] $ReadyFile
)

$ErrorActionPreference = 'Stop'
if ($ApiPort -eq $DatabasePort) { throw 'The API and database require different TCP ports.' }
if (-not $PostgresBin) {
    $command = Get-Command postgres.exe -ErrorAction SilentlyContinue
    if ($command) { $PostgresBin = Split-Path $command.Source }
    else {
        foreach ($major in @(17, 16)) {
            $candidate = Join-Path $env:ProgramFiles "PostgreSQL\$major\bin"
            if (Test-Path -LiteralPath (Join-Path $candidate 'postgres.exe')) { $PostgresBin = $candidate; break }
        }
    }
}
if (-not $PostgresBin -or -not (Test-Path -LiteralPath (Join-Path $PostgresBin 'postgres.exe'))) {
    throw 'PostgreSQL 16 or 17 is required. Set SUBHUB_POSTGRES_BIN to its bin directory.'
}
if (-not (Test-Path -LiteralPath $ApiPath)) { throw "API executable missing: $ApiPath" }
if (-not $NoDesktop -and -not (Test-Path -LiteralPath $DesktopPath)) { throw "Desktop executable missing: $DesktopPath" }

function Invoke-PgTool([string] $Name, [string[]] $Arguments) {
    & (Join-Path $PostgresBin "$Name.exe") @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Name failed with exit code $LASTEXITCODE." }
}

function Initialize-LocalSecret([string] $File) {
    if (Test-Path -LiteralPath $File) { return }
    $bytes = New-Object byte[] 32
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    [IO.File]::WriteAllText($File, [Convert]::ToBase64String($bytes), [Text.Encoding]::ASCII)
}

$RuntimePath = [IO.Path]::GetFullPath($RuntimePath)
$RuntimePath = (New-Item -ItemType Directory -Path $RuntimePath -Force).FullName
$lock = [IO.File]::Open((Join-Path $RuntimePath 'instance.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
$data = Join-Path $RuntimePath 'postgres'
$dbLog = Join-Path $RuntimePath 'postgres.log'
$api = $null
$database = $null
try {
    $keyFile = Join-Path $RuntimePath 'jwt.key'
    $ownerFile = Join-Path $RuntimePath 'postgres.key'
    $appFile = Join-Path $RuntimePath 'app-db.key'
    $demoFile = Join-Path $RuntimePath 'demo-password.key'
    foreach ($file in @($keyFile, $ownerFile, $appFile)) { Initialize-LocalSecret $file }

    if (-not (Test-Path -LiteralPath $data)) {
        $staging = Join-Path $RuntimePath ('postgres-init-' + [guid]::NewGuid().ToString('N'))
        Invoke-PgTool 'initdb' @('-D', $staging, '-U', 'postgres', '-A', 'scram-sha-256', '--encoding=UTF8', '--locale=C', "--pwfile=$ownerFile")
        $stagingPath = (Resolve-Path -LiteralPath $staging).ProviderPath
        if ((Split-Path -Parent $stagingPath) -ne $RuntimePath -or (Split-Path -Parent $data) -ne $RuntimePath) {
            throw 'PostgreSQL data must be staged inside the runtime directory.'
        }
        Move-Item -LiteralPath $stagingPath -Destination $data
    }
    if (-not (Test-Path -LiteralPath (Join-Path $data 'global\pg_control'))) { throw "Incomplete PostgreSQL cluster: $data" }
    $database = Start-Process -FilePath (Join-Path $PostgresBin 'postgres.exe') -ArgumentList @('-D', "`"$data`"", '-h', '127.0.0.1', '-p', $DatabasePort) -WindowStyle Hidden -PassThru -RedirectStandardError $dbLog -RedirectStandardOutput (Join-Path $RuntimePath 'postgres.out.log')
    for ($attempt = 0; $attempt -lt 30; $attempt++) {
        if ($database.HasExited) { throw "PostgreSQL stopped. See $dbLog" }
        & (Join-Path $PostgresBin 'pg_isready.exe') -q -h 127.0.0.1 -p $DatabasePort -t 2
        if ($LASTEXITCODE -eq 0) { break }
        Start-Sleep -Milliseconds 300
    }
    if ($LASTEXITCODE -ne 0) { throw "PostgreSQL did not start. See $dbLog" }

    $env:PGCONNECT_TIMEOUT = '4'
    $env:PGCLIENTENCODING = 'UTF8'
    $env:PGPASSWORD = [IO.File]::ReadAllText($ownerFile)
    $env:SUBHUB_DB_APP_PASSWORD = [IO.File]::ReadAllText($appFile)
    $psql = @('-X', '-h', '127.0.0.1', '-p', "$DatabasePort", '-U', 'postgres', '-v', 'ON_ERROR_STOP=1')
    $databaseExists = Invoke-PgTool 'psql' ($psql + @('-d', 'postgres', '-Atc', "SELECT 1 FROM pg_database WHERE datname = 'subhub'"))
    if ($databaseExists -ne '1') { Invoke-PgTool 'psql' ($psql + @('-d', 'postgres', '-c', 'CREATE DATABASE subhub')) }
    $installed = Invoke-PgTool 'psql' ($psql + @('-d', 'subhub', '-Atc', "SELECT to_regclass('public.users') IS NOT NULL"))
    if ($installed -ne 't') {
        Initialize-LocalSecret $demoFile
        $schema = @('01_schema.sql', '02_logic.sql', '03_seed.sql', '04_app_role.sql') |
            ForEach-Object { @('-f', (Join-Path $PSScriptRoot "db\$_")) }
        $env:SUBHUB_DEMO_PASSWORD = [IO.File]::ReadAllText($demoFile)
        try { Invoke-PgTool 'psql' ($psql + @('-d', 'subhub', '--single-transaction') + $schema) }
        finally { Remove-Item Env:SUBHUB_DEMO_PASSWORD }
    }

    $base = "http://127.0.0.1:$ApiPort/"
    $env:ConnectionStrings__Default = "Host=127.0.0.1;Port=$DatabasePort;Database=subhub;Username=subhub_api;Password=$env:SUBHUB_DB_APP_PASSWORD"
    $env:Jwt__Key = [IO.File]::ReadAllText($keyFile)
    $env:SubHub__StatePath = $RuntimePath
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    $env:ASPNETCORE_URLS = $base.TrimEnd('/')
    $env:SUBHUB_API_URL = $base
    $apiLog = Join-Path $RuntimePath 'api.log'
    $api = Start-Process -FilePath $ApiPath -WorkingDirectory (Split-Path $ApiPath) -WindowStyle Hidden -PassThru -RedirectStandardOutput $apiLog -RedirectStandardError (Join-Path $RuntimePath 'api.err.log')
    $ready = $false
    for ($attempt = 0; $attempt -lt 40; $attempt++) {
        if ($api.HasExited) { throw "API stopped. See $apiLog" }
        try {
            $null = Invoke-RestMethod -Uri "${base}api/categories" -TimeoutSec 3
            $ready = $true
            break
        } catch { Start-Sleep -Milliseconds 350 }
    }
    if (-not $ready) { throw "API did not become ready. See $apiLog" }
    Write-Host "SubHub is running at $base. Keep this window open. Press Ctrl+C to stop."
    if ($ReadyFile) { [IO.File]::WriteAllText($ReadyFile, $base) }
    if (-not $NoBrowser) { Start-Process $base }
    if (-not $NoDesktop) { Start-Process -FilePath $DesktopPath -WorkingDirectory (Split-Path $DesktopPath) }
    while (-not $api.HasExited -and -not $database.HasExited) { Start-Sleep -Seconds 2 }
    throw "A SubHub process stopped. See $RuntimePath"
} finally {
    if ($api -and -not $api.HasExited) { $api.Kill(); $api.WaitForExit() }
    if ($database -and -not $database.HasExited) {
        & (Join-Path $PostgresBin 'pg_ctl.exe') -D $data -m fast -w -t 10 stop | Out-Null
    }
    $lock.Dispose()
}
