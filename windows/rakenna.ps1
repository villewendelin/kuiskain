# Rakentaa Windows-version: windows/tulos/Kuiskain-Windows.exe
# Käyttö:  pwsh windows/rakenna.ps1            (tarvitaan .NET SDK 10 tai uudempi)
#          pwsh windows/rakenna.ps1 -Testaa    ajaa lisäksi testit, itsetestin ja näkymien kuvat
param([switch]$Testaa, [string]$Versio)
$ErrorActionPreference = 'Stop'; $PSNativeCommandUseErrorActionPreference = $true
Set-Location $PSScriptRoot
$tulos = Join-Path $PSScriptRoot 'tulos'; if (Test-Path $tulos) { Remove-Item $tulos -Recurse -Force }; New-Item $tulos -ItemType Directory | Out-Null

# Microsoftin C++-kirjastot mukaan, koska kaikissa koneissa ei ole niitä valmiina. Microsoft sallii niiden jakelun ohjelman mukana.
$vc = Join-Path $PSScriptRoot 'Kuiskain/vcruntime'
if ($IsWindows) {
    if (Test-Path $vc) { Remove-Item $vc -Recurse -Force }; New-Item $vc -ItemType Directory | Out-Null
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    foreach ($n in 'vcruntime140.dll', 'vcruntime140_1.dll', 'msvcp140.dll', 'vcomp140.dll') {
        $f = & $vswhere -latest -products * -find "VC\Redist\MSVC\*\x64\Microsoft.VC*\$n" | Where-Object { $_ -notmatch 'onecore|debug' } | Sort-Object | Select-Object -Last 1
        if (-not $f) { throw "Kirjastoa $n ei löydy. Asenna Visual Studio Build Tools (C++)." }
        Copy-Item $f $vc
    }
} else { Write-Warning 'Muu kuin Windows: C++-kirjastot eivät tule mukaan. Tätä tiedostoa ei saa julkaista.' }

$lisa = @(); if ($Versio) { $lisa += "-p:Version=$Versio" }
dotnet build Testit -c Release -v q
dotnet run --project Testit -c Release --no-build
dotnet publish Kuiskain -c Release -v q -o "$tulos/julkaisu" @lisa
Move-Item "$tulos/julkaisu/Kuiskain.exe" "$tulos/Kuiskain-Windows.exe"
$muut = Get-ChildItem "$tulos/julkaisu" -Recurse -File; if ($muut) { throw "Julkaisussa on irrallisia tiedostoja: $($muut.Name -join ', ')" }
Remove-Item "$tulos/julkaisu" -Recurse -Force
$h = (Get-FileHash "$tulos/Kuiskain-Windows.exe" -Algorithm SHA256).Hash.ToLower(); "$h  Kuiskain-Windows.exe" | Set-Content "$tulos/Kuiskain-Windows.exe.sha256"
Write-Host ("Valmis: Kuiskain-Windows.exe, {0:N0} Mt" -f ((Get-Item "$tulos/Kuiskain-Windows.exe").Length / 1MB))

if ($Testaa -and $IsWindows) {
    $exe = "$tulos/Kuiskain-Windows.exe"; $env:KUISKAIN_KANSIO = Join-Path ([IO.Path]::GetTempPath()) 'kuiskain-testikansio'
    function Aja([string]$nimi, [string[]]$valitsimet, [string]$raportti) {
        $p = Start-Process $exe -ArgumentList $valitsimet -PassThru; if (-not $p.WaitForExit(300000)) { $p.Kill(); throw "$nimi ei valmistunut" }
        if ($raportti -and (Test-Path $raportti)) { Get-Content $raportti -Encoding utf8 | Write-Host }; if ($p.ExitCode -ne 0) { throw "$nimi epäonnistui ($($p.ExitCode))" }; Write-Host "$nimi ok"
    }
    Aja 'Kuvat' @('--kuvat', "`"$tulos/kuvat`"") "$tulos/kuvat/virhe.txt"
    Aja 'Itsetesti' @('--itsetesti', "`"$tulos/itsetesti.txt`"") "$tulos/itsetesti.txt"
    Remove-Item Env:KUISKAIN_KANSIO
}
