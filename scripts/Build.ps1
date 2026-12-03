param([Parameter(Mandatory)][string] $GamePath)

$ErrorActionPreference = 'Stop'
$resolvedGame = (Resolve-Path -LiteralPath $GamePath).Path
Push-Location (Join-Path $PSScriptRoot '..')
try {
    dotnet build src/Dux/Dux.csproj -c Release -t:PackageMod "-p:VagrusGameDir=$resolvedGame"
    if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)." }
} finally {
    Pop-Location
}
