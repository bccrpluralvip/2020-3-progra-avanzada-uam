$ErrorActionPreference = 'Stop'

$apiUrl = 'http://localhost:5053'
$mvcProject = Join-Path $PSScriptRoot 'Quiniela.Mvc/Quiniela.Mvc.csproj'
$apiProjectDirectory = Join-Path $PSScriptRoot 'Quiniela.Api'
$apiAssembly = Join-Path $apiProjectDirectory 'bin/Debug/net10.0/Quiniela.Api.dll'
$logDirectory = Join-Path $PSScriptRoot 'bin/quiniela-dev'

dotnet build (Join-Path $PSScriptRoot 'Quiniela.slnx') --configuration Debug
if ($LASTEXITCODE -ne 0) {
    throw 'The Quiniela build failed.'
}

$null = New-Item -ItemType Directory -Path $logDirectory -Force
$apiLog = Join-Path $logDirectory 'api.log'
$apiErrorLog = Join-Path $logDirectory 'api.error.log'
$previousApiUrl = $env:Api__BaseUrl
$previousKeyDirectory = $env:Authentication__SharedKeyDirectory
$api = $null

try {
    $env:Api__BaseUrl = "$apiUrl/"
    if (!$env:Authentication__SharedKeyDirectory) {
        $env:Authentication__SharedKeyDirectory = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Quiniela/DataProtection'
    }

    $api = Start-Process -FilePath 'dotnet' -ArgumentList @(
        ("`"{0}`"" -f $apiAssembly), '--urls', $apiUrl, '--environment', 'Development'
    ) -WorkingDirectory $apiProjectDirectory -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput $apiLog -RedirectStandardError $apiErrorLog

    $ready = $false
    for ($attempt = 0; $attempt -lt 20 -and !$api.HasExited; $attempt++) {
        try {
            $null = Invoke-WebRequest "$apiUrl/openapi/v1.json" -UseBasicParsing -TimeoutSec 1
            $ready = $true
            break
        } catch {
            Start-Sleep -Milliseconds 250
        }
    }

    if (!$ready -or $api.HasExited) {
        throw "Quiniela.Api failed to start. Check $apiLog and $apiErrorLog."
    }

    $null = dotnet dev-certs https --check
    $mvcProfile = 'https'
    $mvcUrl = 'https://localhost:7158'
    if ($LASTEXITCODE -ne 0) {
        $mvcProfile = 'http'
        $mvcUrl = 'http://localhost:5159'
        Write-Warning 'A development certificate is required for Google sign-in. Run dotnet dev-certs https --trust to enable HTTPS.'
    }

    Write-Host "Quiniela.Api is listening at $apiUrl. Logs are in $logDirectory."
    Write-Host "Open $mvcUrl in your browser."
    dotnet run --project $mvcProject --configuration Debug --no-build --launch-profile $mvcProfile -- --environment Development
    if ($LASTEXITCODE -ne 0) {
        throw 'Quiniela.Mvc exited with an error.'
    }
} finally {
    if ($null -ne $api -and !$api.HasExited) {
        Stop-Process -Id $api.Id
    }
    $env:Api__BaseUrl = $previousApiUrl
    $env:Authentication__SharedKeyDirectory = $previousKeyDirectory
}
