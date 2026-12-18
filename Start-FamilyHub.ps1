[CmdletBinding()]
param(
    [switch]$UpdateDatabase,
    [switch]$NoBrowser,
    [ValidateRange(10, 900)]
    [int]$StartupTimeoutSeconds = 180
)

# Store in the FamilyHub Git root, next to FamilyHub.slnx.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$apiUrl = 'https://localhost:7089/health'
$webUrl = 'https://localhost:7084/account/login'
$webReadyUrl = 'https://localhost:7084/health'

function Invoke-Native {
    param([string]$Command, [string[]]$Arguments)
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Command fehlgeschlagen: $($Arguments -join ' ')"
    }
}

function Test-DockerReady {
    try {
        $ErrorActionPreference = 'Continue'
        & docker info --format '{{.ServerVersion}}' 2>$null | Out-Null
        return ($LASTEXITCODE -eq 0)
    }
    catch { return $false }
}

function Test-PostgresReady {
    try {
        $ErrorActionPreference = 'Continue'
        & docker compose exec -T postgres pg_isready -U familyhub -d familyhub 2>$null | Out-Null
        return ($LASTEXITCODE -eq 0)
    }
    catch { return $false }
}

function Test-HttpReady {
    param([string]$Url)
    try {
        $response = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 3
        return ($response.StatusCode -eq 200)
    }
    catch { return $false }
}

function Test-ServerPort {
    param([int]$Port)
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $connection = $client.ConnectAsync('localhost', $Port)
        return ($connection.Wait(1000) -and $client.Connected)
    }
    catch { return $false }
    finally { $client.Dispose() }
}

function Wait-UntilReady {
    param([string]$Name, [scriptblock]$Check)
    Write-Host "Warte auf $Name ..." -ForegroundColor Cyan
    $watch = [Diagnostics.Stopwatch]::StartNew()
    do {
        if (& $Check) {
            Write-Host "$Name ist bereit." -ForegroundColor Green
            return
        }
        Start-Sleep -Seconds 2
    } while ($watch.Elapsed.TotalSeconds -lt $StartupTimeoutSeconds)
    throw "$Name nach $StartupTimeoutSeconds Sekunden nicht erreichbar. Bitte Konsolenausgabe pruefen."
}

function Start-FamilyHubProject {
    param([string]$Name, [string]$ProjectPath, [string]$Url, [int]$Port)
    if (Test-HttpReady -Url $Url) {
        Write-Host "$Name ist bereits erreichbar; wird nicht erneut gestartet." -ForegroundColor Green
        return
    }

    if (Test-ServerPort -Port $Port) {
        Wait-UntilReady -Name "$Name (Port $Port bereits belegt)" -Check {
            Test-HttpReady -Url $Url
        }
        return
    }

    Write-Host "Starte $Name in separater Konsole..." -ForegroundColor Cyan
    $command = "dotnet run --project $ProjectPath --launch-profile https"
    Start-Process -FilePath 'powershell.exe' -WorkingDirectory $root -ArgumentList @('-NoProfile', '-NoExit', '-Command', $command)
    Wait-UntilReady -Name $Name -Check { Test-HttpReady -Url $Url }
}

foreach ($file in @('FamilyHub.slnx', 'docker-compose.yml',
    'src/FamilyHub.Api/FamilyHub.Api.csproj',
    'src/FamilyHub.Web/FamilyHub.Web.csproj')) {
    if (-not (Test-Path -LiteralPath (Join-Path $root $file) -PathType Leaf)) {
        throw "Datei fehlt: $file. Lege dieses Skript im Git-Stammverzeichnis ab."
    }
}
$null = Get-Command docker -ErrorAction Stop
$null = Get-Command dotnet -ErrorAction Stop
$null = Get-Command powershell.exe -ErrorAction Stop

Push-Location -LiteralPath $root
try {
    if (-not (Test-DockerReady)) {
        Write-Host 'Docker Engine ist noch nicht bereit.' -ForegroundColor Yellow
        $dockerDesktop = Join-Path $env:ProgramFiles 'Docker\Docker\Docker Desktop.exe'
        if (-not (Test-Path -LiteralPath $dockerDesktop -PathType Leaf)) {
            throw 'Docker Desktop nicht am Standardpfad gefunden. Bitte manuell starten und erneut versuchen.'
        }
        if (-not (Get-Process -Name 'Docker Desktop' -ErrorAction SilentlyContinue)) {
            Write-Host 'Starte Docker Desktop...' -ForegroundColor Cyan
            Start-Process -FilePath $dockerDesktop
        }
        Wait-UntilReady -Name 'Docker Engine' -Check { Test-DockerReady }
    }

    Write-Host 'Starte PostgreSQL...' -ForegroundColor Cyan
    Invoke-Native -Command 'docker' -Arguments @('compose','up','-d','postgres')
    Wait-UntilReady -Name 'PostgreSQL' -Check { Test-PostgresReady }

    if ($UpdateDatabase) {
        Write-Host 'Wende vorhandene EF-Core-Migrationen an...' -ForegroundColor Cyan
        Invoke-Native -Command 'dotnet' -Arguments @('ef','database','update',
            '--project','src/FamilyHub.Infrastructure','--startup-project','src/FamilyHub.Api')
    }

    Start-FamilyHubProject -Name 'FamilyHub.Api' -ProjectPath 'src/FamilyHub.Api' -Url $apiUrl -Port 7089
    Start-FamilyHubProject -Name 'FamilyHub.Web' -ProjectPath 'src/FamilyHub.Web' -Url $webReadyUrl -Port 7084

    Write-Host ''
    Write-Host 'FamilyHub erfolgreich gestartet!' -ForegroundColor Green
    Write-Host "API: $apiUrl"
    Write-Host "Web: $webUrl"
    Write-Host 'Zum Beenden Ctrl+C in den jeweiligen API- und Web-Konsolen.'
    Write-Host 'PostgreSQL bleibt gestartet. Stoppen: docker compose stop postgres'
    if (-not $NoBrowser) {
        Start-Process $webUrl
    }
}
finally {
    Pop-Location
}
