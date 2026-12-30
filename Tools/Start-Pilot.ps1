#Requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Origin,
    [Parameter(Mandatory=$true)][string]$BindAddress,
    [Parameter(Mandatory=$true)][string]$ClientNetwork,
    [Parameter(Mandatory=$true)][string]$Certificate
)
$ErrorActionPreference = 'Stop'
if (-not $env:TUYENSINH_WEB_SQLSERVER) { throw 'Configure TUYENSINH_WEB_SQLSERVER for the isolated demo store first.' }
if ($env:TUYENSINH_ADMIN_ACTIVATION) { throw 'Finish local enrollment, then remove TUYENSINH_ADMIN_ACTIVATION.' }
$project = Join-Path (Split-Path -Parent $PSScriptRoot) 'TuyenSinh.Web/TuyenSinh.Web.csproj'
$resolved = (Resolve-Path -LiteralPath $Certificate).ProviderPath
$settings = @{
    DOTNET_ENVIRONMENT='Production'
    ASPNETCORE_ENVIRONMENT='Production'
    TUYENSINH_STORE_PROVIDER='SqlServer'
    TUYENSINH_PILOT_ORIGIN=$Origin
    TUYENSINH_PILOT_BIND=$BindAddress
    TUYENSINH_PILOT_CLIENTS=$ClientNetwork
    TUYENSINH_PILOT_PFX=$resolved
}
$prior = @{}
foreach ($name in $settings.Keys) { $prior[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
$prior['TUYENSINH_PILOT_PFX_PASSWORD'] = $env:TUYENSINH_PILOT_PFX_PASSWORD
$secret = Read-Host -Prompt 'PFX password' -AsSecureString
try {
    foreach ($name in $settings.Keys) { [Environment]::SetEnvironmentVariable($name, $settings[$name], 'Process') }
    $env:TUYENSINH_PILOT_PFX_PASSWORD = [System.Net.NetworkCredential]::new('', $secret).Password
    dotnet run --no-launch-profile --project $project --configuration Release
    if ($LASTEXITCODE -ne 0) { throw 'Pilot did not exit normally. Check startup and configuration.' }
}
finally {
    $secret.Dispose()
    foreach ($name in $prior.Keys) { [Environment]::SetEnvironmentVariable($name, $prior[$name], 'Process') }
}
