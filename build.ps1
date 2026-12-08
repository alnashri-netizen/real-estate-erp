$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "C# compiler not found at $csc"
}

$outExe = Join-Path $root "RealEstateERP.exe"
$srcFiles = @(
    (Join-Path $root "src\Models.cs"),
    (Join-Path $root "src\HttpServer.cs"),
    (Join-Path $root "src\DataStore.cs"),
    (Join-Path $root "src\ErpEngine.cs"),
    (Join-Path $root "src\Program.cs")
)

& $csc /nologo /target:exe /out:$outExe `
    /r:System.dll `
    /r:System.Core.dll `
    /r:System.Web.Extensions.dll `
    /r:System.IO.Compression.dll `
    /r:System.IO.Compression.FileSystem.dll `
    $srcFiles

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}
Write-Output ("BUILD_SUCCESS: " + $outExe)
