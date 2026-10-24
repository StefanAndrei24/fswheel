$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
$output = Join-Path $repository 'artifacts/internal'

Push-Location (Join-Path $repository 'FE/wheel')
try {
    flutter pub get
    if ($LASTEXITCODE -ne 0) { throw 'Flutter dependency restore failed.' }
    flutter build web --release --no-web-resources-cdn
    if ($LASTEXITCODE -ne 0) { throw 'Flutter build failed.' }
}
finally { Pop-Location }

Push-Location $repository
try {
    dotnet publish API/src/FS.Wheel.Api/FS.Wheel.Api.csproj -c Release -o $output
    if ($LASTEXITCODE -ne 0) { throw 'API publish failed.' }
    $webRoot = Join-Path $output 'wwwroot'
    New-Item -ItemType Directory -Force -Path $webRoot | Out-Null
    Copy-Item -Path (Join-Path $repository 'FE/wheel/build/web/*') -Destination $webRoot -Recurse -Force
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'EF tool restore failed.' }
    $previousConnection = $env:ConnectionStrings__Wheel
    try {
        # Generating SQL does not connect to a database; the EF factory still needs provider settings.
        if ([string]::IsNullOrWhiteSpace($previousConnection)) {
            $env:ConnectionStrings__Wheel = 'Server=localhost;Database=FSWheel;Integrated Security=True;TrustServerCertificate=True'
        }
        dotnet tool run dotnet-ef migrations script --idempotent --project API/src/FS.Wheel.Infrastructure/FS.Wheel.Infrastructure.csproj --startup-project API/src/FS.Wheel.Infrastructure/FS.Wheel.Infrastructure.csproj --output (Join-Path $output 'migrate.sql')
        if ($LASTEXITCODE -ne 0) { throw 'Migration script generation failed.' }
    }
    finally { $env:ConnectionStrings__Wheel = $previousConnection }
    Copy-Item -LiteralPath (Join-Path $repository 'docs/internal-hosting.md') -Destination (Join-Path $output 'INSTALL.md') -Force
    Write-Host "Internal web application: $output"
    Write-Host 'Configure SQL and accounts as described in docs/internal-hosting.md.'
}
finally { Pop-Location }
