param([switch]$RunWeb)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$exe=$env:Ocr__Tesseract
if (!$exe) { $exe=[Environment]::GetEnvironmentVariable('Ocr__Tesseract','User') }
if (!$exe -or !(Test-Path -LiteralPath $exe -PathType Leaf)) {
    $cmd=Get-Command tesseract.exe -ErrorAction SilentlyContinue
    if ($cmd) { $exe=$cmd.Source }
}
if (!$exe -or !(Test-Path -LiteralPath $exe -PathType Leaf)) {
    $found=Get-ChildItem -Path $env:ProgramFiles,"${env:ProgramFiles(x86)}","$env:LOCALAPPDATA\Programs","$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Filter tesseract.exe -File -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if (!$found) { throw 'Khong tim thay Tesseract. Cai UB-Mannheim.TesseractOCR truoc.' }
    $exe=$found.FullName
}
$env:Ocr__Tesseract=$exe
$env:Ocr__Diagnostics='true'
foreach ($tool in @('Ocr__PdfToPpm','Ocr__PdfInfo')) {
    if (![Environment]::GetEnvironmentVariable($tool,'Process')) {
        $value=[Environment]::GetEnvironmentVariable($tool,'User')
        if ($value) { [Environment]::SetEnvironmentVariable($tool,$value,'Process') }
    }
}
Write-Host "Tesseract:" $exe
$langs=& $exe --list-langs
$langs | Write-Host
if ($LASTEXITCODE -ne 0 -or !($langs -contains 'vie') -or !($langs -contains 'eng')) {
    throw 'Can co eng va vie trong danh sach ngon ngu Tesseract.'
}
# Real native-process check on synthetic repository sample only.
$env:OMP_THREAD_LIMIT='2'
$sample=Join-Path $root 'Data\OcrDemo\Bang_CaNam_gia_lap.png'
$tmp=Join-Path ([IO.Path]::GetTempPath()) ('tuyensinh-ocr-check-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    $prefix=Join-Path $tmp 'sample'
    & $exe $sample $prefix -l 'vie+eng' --psm 6 -c preserve_interword_spaces=1 -c tessedit_create_txt=1 -c tessedit_create_tsv=1
    if ($LASTEXITCODE -ne 0 -or !(Test-Path "$prefix.txt") -or !(Test-Path "$prefix.tsv")) {
        throw 'Tesseract khong doc duoc anh gia lap. Kiem tra cai dat truoc khi chay web.'
    }
    Write-Host 'NATIVE TESSERACT: PASS'
} finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force
}
if($RunWeb) {
    Write-Host "Trace:" (Join-Path $env:LOCALAPPDATA 'TuyenSinhBTL\ocr-trace.log')
    Write-Host 'Keep this PowerShell open and visit http://localhost:5219/login'
    dotnet run --project (Join-Path $root 'TuyenSinh.Web\TuyenSinh.Web.csproj') --launch-profile TuyenSinh.Web -- --urls http://localhost:5219
    Write-Host "Web exit code:" $LASTEXITCODE
}
