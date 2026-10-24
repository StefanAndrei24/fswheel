param(
    [string] $AdminEmail = 'admin@foundationsoft.com',
    [Security.SecureString] $AdminPassword,
    [ValidateRange(1024, 65535)] [int] $Port = 7464
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
$output = Join-Path $repository 'artifacts/accounts-v2'
if (!$AdminPassword) { $AdminPassword = Read-Host 'Initial administrator password (used only if no administrator exists)' -AsSecureString }
if ($AdminEmail -notmatch '^[^@\s]+@foundationsoft\.com$') { throw 'Use an @foundationsoft.com administrator email.' }
$initialPassword = ([Net.NetworkCredential]::new('', $AdminPassword)).Password
if ($initialPassword.Length -lt 8) { throw 'Use at least 8 characters.' }

Push-Location $repository
try {
    # This script always targets a separate database; it does not reset existing databases.
    $env:ConnectionStrings__Wheel = 'Server=(localdb)\MSSQLLocalDB;Database=FSWheel_AccountsV2;Integrated Security=True;TrustServerCertificate=True;ConnectRetryCount=0'
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'Tool restore failed.' }
    dotnet tool run dotnet-ef database update --project API/src/FS.Wheel.Infrastructure/FS.Wheel.Infrastructure.csproj --startup-project API/src/FS.Wheel.Infrastructure/FS.Wheel.Infrastructure.csproj --context WheelDbContext
    if ($LASTEXITCODE -ne 0) { throw 'Migration failed.' }
    Push-Location FE/wheel
    try {
        flutter pub get
        if ($LASTEXITCODE -ne 0) { throw 'Flutter restore failed.' }
        flutter build web --release --no-web-resources-cdn
        if ($LASTEXITCODE -ne 0) { throw 'Flutter build failed.' }
    }
    finally { Pop-Location }
    dotnet publish API/src/FS.Wheel.Api/FS.Wheel.Api.csproj -c Release -o $output
    if ($LASTEXITCODE -ne 0) { throw 'API build failed.' }
    New-Item -ItemType Directory -Force -Path (Join-Path $output 'wwwroot') | Out-Null
    Copy-Item -Path FE/wheel/build/web/* -Destination (Join-Path $output 'wwwroot') -Recurse -Force
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    $env:ASPNETCORE_URLS = "https://localhost:$Port"
    $env:BootstrapAdmin__Email = $AdminEmail
    $env:BootstrapAdmin__Password = $initialPassword
    Push-Location $output
    try {
        Write-Host "Test application: https://localhost:$Port (stop with Ctrl+C)"
        dotnet FS.Wheel.Api.dll
    }
    finally { Pop-Location }
}
finally {
    $env:BootstrapAdmin__Password = $null
    $initialPassword = $null
    Pop-Location
}
