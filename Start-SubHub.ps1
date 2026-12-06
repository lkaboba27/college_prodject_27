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
$allowApiFallback = -not $PSBoundParameters.ContainsKey('ApiPort')
$allowDatabaseFallback = -not $PSBoundParameters.ContainsKey('DatabasePort')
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

function Reserve-LocalPort([int] $Port, [bool] $AllowFallback, [int] $FallbackStart, [int] $ExcludedPort = -1) {
    $candidates = @($Port)
    if ($AllowFallback) { $candidates += $FallbackStart..($FallbackStart + 31) }
    foreach ($candidate in $candidates) {
        if ($candidate -eq $ExcludedPort) { continue }
        $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $candidate)
        $listener.ExclusiveAddressUse = $true
        try {
            $listener.Start()
            return $listener
        } catch [Net.Sockets.SocketException] {
            $listener.Stop()
            if ($_.Exception.SocketErrorCode -notin @('AddressAlreadyInUse', 'AccessDenied')) { throw }
        }
    }
    throw "Cannot reserve TCP port $Port on 127.0.0.1. Try a different -ApiPort or -DatabasePort."
}

function Initialize-LocalSecret([string] $File) {
    if (Test-Path -LiteralPath $File) { return }
    $bytes = New-Object byte[] 32
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    [IO.File]::WriteAllText($File, [Convert]::ToBase64String($bytes), [Text.Encoding]::ASCII)
}

function Get-RunningProjectDatabase {
    $lockFile = Join-Path $data 'postmaster.pid'
    if (-not (Test-Path -LiteralPath $lockFile)) { return }
    $details = @(Get-Content -LiteralPath $lockFile -TotalCount 4 -ErrorAction SilentlyContinue)
    $port = 0
    $processId = 0
    if ($details.Count -lt 4 -or -not [int]::TryParse($details[3], [ref]$port) -or $port -lt 1 -or $port -gt 65535) { return }
    if (-not [int]::TryParse($details[0], [ref]$processId) -or $processId -lt 1) { return }
    if ([IO.Path]::GetFullPath($details[1]) -ne $data) { return }
    & (Join-Path $PostgresBin 'pg_isready.exe') -q -h 127.0.0.1 -p $port -t 2
    if ($LASTEXITCODE -ne 0) { return }
    $directory = & (Join-Path $PostgresBin 'psql.exe') -X -w -qAt -h 127.0.0.1 -p $port -U postgres -d postgres -c "SELECT current_setting('data_directory')" 2>$null
    if ($LASTEXITCODE -eq 0 -and $directory -and [IO.Path]::GetFullPath($directory) -eq $data) {
        return @{ Port = $port; Process = (Get-Process -Id $processId -ErrorAction SilentlyContinue) }
    }
}

function Get-ReadyProjectApi {
    if (-not (Test-Path -LiteralPath $stateFile)) { return }
    try {
        $state = Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json
        $process = Get-Process -Id ([int]$state.ApiProcessId) -ErrorAction Stop
        if ($process.Path -ne $ApiPath -or [string]$process.StartTime.ToUniversalTime().Ticks -ne $state.ApiStartedTicks) { return }
        $port = [int]$state.ApiPort
        if ($port -lt 1024 -or $port -gt 65535) { return }
        $base = "http://127.0.0.1:$port/"
        $null = Invoke-RestMethod -Uri "${base}api/categories" -TimeoutSec 2
        return @{ Process = $process; Url = $base; DatabasePort = [int]$state.DatabasePort }
    } catch { return }
}

function Open-ProjectClients([string] $BaseUrl) {
    if ($ReadyFile) { [IO.File]::WriteAllText($ReadyFile, $BaseUrl) }
    if (-not $NoBrowser) { Start-Process $BaseUrl }
    if (-not $NoDesktop) {
        $env:SUBHUB_API_URL = $BaseUrl
        Start-Process -FilePath $DesktopPath -WorkingDirectory (Split-Path $DesktopPath)
    }
}

$RuntimePath = [IO.Path]::GetFullPath($RuntimePath)
$RuntimePath = (New-Item -ItemType Directory -Path $RuntimePath -Force).FullName
$stateFile = Join-Path $RuntimePath 'launcher-state.json'
$ApiPath = (Resolve-Path -LiteralPath $ApiPath).ProviderPath
try {
    $lock = [IO.File]::Open((Join-Path $RuntimePath 'instance.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
} catch [IO.IOException] {
    if (($_.Exception.GetBaseException().HResult -band 0xffff) -ne 32) { throw }
    $existing = Get-ReadyProjectApi
    if (-not $existing) { throw 'SubHub is already starting. See the original launch window for its status.' }
    Write-Host "SubHub is already running at $($existing.Url)."
    Open-ProjectClients $existing.Url
    return
}
$data = Join-Path $RuntimePath 'postgres'
$dbLog = Join-Path $RuntimePath 'postgres.log'
$api = $null
$database = $null
$manageDatabase = $false
$apiReservation = $null
$databaseReservation = $null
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
    $env:PGCONNECT_TIMEOUT = '4'
    $env:PGCLIENTENCODING = 'UTF8'
    $env:PGPASSWORD = [IO.File]::ReadAllText($ownerFile)
    $runningDatabase = Get-RunningProjectDatabase
    if ($runningDatabase) {
        if (-not $allowDatabaseFallback -and $DatabasePort -ne $runningDatabase.Port) {
            throw "This SubHub database is already running on port $($runningDatabase.Port)."
        }
        $DatabasePort = $runningDatabase.Port
        $database = $runningDatabase.Process
        $manageDatabase = $true
        Write-Host "Reusing this SubHub database on port $DatabasePort."
    } else {
        # Keep fallback ports outside the default Windows range for outbound connections.
        $databaseReservation = Reserve-LocalPort $DatabasePort $allowDatabaseFallback 15432 $ApiPort
        $DatabasePort = $databaseReservation.LocalEndpoint.Port
        $databaseReservation.Stop()
        $databaseReservation = $null
        $database = Start-Process -FilePath (Join-Path $PostgresBin 'postgres.exe') -ArgumentList @('-D', "`"$data`"", '-h', '127.0.0.1', '-p', $DatabasePort) -WindowStyle Hidden -PassThru -RedirectStandardError $dbLog -RedirectStandardOutput (Join-Path $RuntimePath 'postgres.out.log')
        $manageDatabase = $true
        for ($attempt = 0; $attempt -lt 30; $attempt++) {
            if ($database.HasExited) {
                $failure = Select-String -LiteralPath $dbLog -Pattern 'FATAL:|PANIC:' | Select-Object -Last 1 -ExpandProperty Line
                throw "PostgreSQL stopped. $failure See $dbLog"
            }
            & (Join-Path $PostgresBin 'pg_isready.exe') -q -h 127.0.0.1 -p $DatabasePort -t 2
            if ($LASTEXITCODE -eq 0) { break }
            Start-Sleep -Milliseconds 300
        }
        if ($LASTEXITCODE -ne 0) { throw "PostgreSQL did not start. See $dbLog" }
    }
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

    $existing = Get-ReadyProjectApi
    if ($existing -and $existing.DatabasePort -eq $DatabasePort) {
        $api = $existing.Process
        $base = $existing.Url
        $ApiPort = ([uri]$base).Port
    } else {
        $apiReservation = Reserve-LocalPort $ApiPort $allowApiFallback 5081 $DatabasePort
        $ApiPort = $apiReservation.LocalEndpoint.Port
        $base = "http://127.0.0.1:$ApiPort/"
        $env:ConnectionStrings__Default = "Host=127.0.0.1;Port=$DatabasePort;Database=subhub;Username=subhub_api;Password=$env:SUBHUB_DB_APP_PASSWORD"
        $env:Jwt__Key = [IO.File]::ReadAllText($keyFile)
        $env:SubHub__StatePath = $RuntimePath
        $env:ASPNETCORE_ENVIRONMENT = 'Production'
        $env:ASPNETCORE_URLS = $base.TrimEnd('/')
        $apiLogName = 'api'
        if ($runningDatabase -and (Test-Path -LiteralPath (Join-Path $RuntimePath 'api.log'))) {
            $apiLogName = 'api-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
        }
        $apiLog = Join-Path $RuntimePath "$apiLogName.log"
        $apiReservation.Stop()
        $apiReservation = $null
        $api = Start-Process -FilePath $ApiPath -WorkingDirectory (Split-Path $ApiPath) -WindowStyle Hidden -PassThru -RedirectStandardOutput $apiLog -RedirectStandardError (Join-Path $RuntimePath "$apiLogName.err.log")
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
    }
    $stateJson = @{
        ApiProcessId = $api.Id
        ApiStartedTicks = [string]$api.StartTime.ToUniversalTime().Ticks
        ApiPort = $ApiPort
        DatabasePort = $DatabasePort
    } | ConvertTo-Json -Compress
    [IO.File]::WriteAllText($stateFile, $stateJson)
    Write-Host "PostgreSQL port: $DatabasePort. Web port: $ApiPort."
    Write-Host "SubHub is running at $base. Keep this window open. Press Ctrl+C to stop."
    Open-ProjectClients $base
    while (-not $api.HasExited -and (-not $database -or -not $database.HasExited)) { Start-Sleep -Seconds 2 }
    throw "A SubHub process stopped. See $RuntimePath"
} finally {
    if ($apiReservation) { $apiReservation.Stop() }
    if ($databaseReservation) { $databaseReservation.Stop() }
    if ($api -and -not $api.HasExited) { $api.Kill(); $api.WaitForExit() }
    if ($manageDatabase -and (-not $database -or -not $database.HasExited) -and
        (Test-Path -LiteralPath (Join-Path $data 'postmaster.pid'))) {
        & (Join-Path $PostgresBin 'pg_ctl.exe') -D $data -m fast -w -t 10 stop | Out-Null
    }
    if ($api) { Remove-Item -LiteralPath $stateFile -ErrorAction SilentlyContinue }
    $lock.Dispose()
}
