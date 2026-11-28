[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repositorio = Split-Path -Parent $PSScriptRoot
$projeto = Join-Path $repositorio 'backend/MesaClara.Api/MesaClara.Api.csproj'
$sdkPortatil = Join-Path (Split-Path -Parent $repositorio) 'dotnet-sdk/dotnet.exe'
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue

if (Test-Path -LiteralPath $sdkPortatil) {
    $dotnetExe = $sdkPortatil
} elseif ($dotnet) {
    $dotnetExe = $dotnet.Source
} else {
    throw 'Instale o SDK do .NET 10 para configurar o sandbox.'
}

$tokenProtegido = Read-Host 'Token de staging da Juntos Se Faz' -AsSecureString
if ($tokenProtegido.Length -eq 0) {
    throw 'Informe o token de staging.'
}

$tokenPtr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($tokenProtegido)
try {
    $token = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($tokenPtr).Trim()
    if ([string]::IsNullOrWhiteSpace($token)) {
        throw 'Informe o token de staging.'
    }

    @{ 'Gateway:Token' = $token } | ConvertTo-Json -Compress | & $dotnetExe user-secrets set --project $projeto
    if ($LASTEXITCODE -ne 0) {
        throw 'O .NET não conseguiu salvar o token localmente.'
    }
} finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($tokenPtr)
    $tokenProtegido.Dispose()
    Remove-Variable token -ErrorAction SilentlyContinue
}
