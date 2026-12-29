# Koko käyttäjän polku puhtaalla testikoneella (GitHub Actions). ÄLÄ aja omalla koneella: asentaa virtuaalisen äänilaitteen.
if ($env:GITHUB_ACTIONS -ne 'true') { throw 'vain testikoneella' }
$ErrorActionPreference = 'Continue'; $R = "$PSScriptRoot\tulos\polku"; New-Item $R -ItemType Directory -Force | Out-Null; $script:V = 0
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes, System.Speech
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Nappi { [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte sc, uint f, UIntPtr x); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); }
'@
function Rivi($t) { $t | Tee-Object -FilePath "$R\tulos.txt" -Append | Write-Host }
function Ok($e, $n) { if ($e) { Rivi "ok    $n" } else { Rivi "VIKA  $n"; $script:V = 1 } }
function Kuva($n) { $b = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $k = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($k); $g.CopyFromScreen(0, 0, 0, 0, $k.Size); $k.Save("$R\$n.png"); $g.Dispose(); $k.Dispose() }
$AE = [Windows.Automation.AutomationElement]; $TS = [Windows.Automation.TreeScope]
function Ikkuna { $p = Get-Process Kuiskain -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1; if ($p) { $AE::FromHandle($p.MainWindowHandle) } }
function Osa($nimi, $tyyppi) { $i = Ikkuna; if (-not $i) { return }; $i.FindAll($TS::Descendants, (New-Object Windows.Automation.PropertyCondition $AE::ControlTypeProperty, $tyyppi)) | Where-Object { $_.Current.Name -like "$nimi*" -and -not $_.Current.IsOffscreen } | Select-Object -First 1 }
$BT = [Windows.Automation.ControlType]::Button; $RT = [Windows.Automation.ControlType]::RadioButton
function Paina($nimi, $s = 20) {
    for ($i = 0; $i -lt $s * 2; $i++) { $o = Osa $nimi $BT; if ($o -and $o.Current.IsEnabled) { $o.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 1; return $true }; Start-Sleep -Milliseconds 500 }; $false }
function Ctrl($alas) { [Nappi]::keybd_event(0xA3, 0x1D, $(if ($alas) { 1 } else { 3 }), [UIntPtr]::Zero) }
$puhe = New-Object System.Speech.Synthesis.SpeechSynthesizer
function Sanele($t) { Ctrl $true; Start-Sleep -Milliseconds 600; $puhe.Speak($t); Start-Sleep -Milliseconds 400; Ctrl $false }

# 1. Virtuaalinen äänikaapeli: koneen puhe menee suoraan mikrofoniin
$t = "$env:RUNNER_TEMP\vb"; curl.exe -sSfL -o "$t.zip" https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack43.zip; Expand-Archive "$t.zip" $t -Force
$c = (Get-ChildItem $t -Filter *.cat | Select-Object -First 1 | Get-AuthenticodeSignature).SignerCertificate
if ($c) { $s = New-Object Security.Cryptography.X509Certificates.X509Store 'TrustedPublisher', 'LocalMachine'; $s.Open('ReadWrite'); $s.Add($c); $s.Close() }
Start-Service audiosrv; $a = Start-Process "$t\VBCABLE_Setup_x64.exe" -ArgumentList '-i', '-h' -PassThru; if (-not $a.WaitForExit(90000)) { $a.Kill(); Rivi 'tieto  äänikaapelin asennus ei valmistunut' }
Start-Sleep 3; Restart-Service audiosrv -Force; Start-Sleep 3
foreach ($k in 'HKLM', 'HKCU') { foreach ($x in 'microphone', 'microphone\NonPackaged') { $q = "${k}:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\$x"; New-Item $q -Force | Out-Null; Set-ItemProperty $q Value Allow } }
Rivi ('tieto  äänilaitteet: ' + ((Get-PnpDevice -Class AudioEndpoint -Status OK -ErrorAction SilentlyContinue | ForEach-Object FriendlyName) -join ', '))
try { $puhe.SetOutputToDefaultAudioDevice() } catch { Rivi "tieto  puhe: $_" }

# 2. Lataus selaimella ja ensimmäinen avaus
$exe = "$env:USERPROFILE\Downloads\Kuiskain-Windows.exe"; New-Item (Split-Path $exe) -ItemType Directory -Force | Out-Null; Copy-Item "$PSScriptRoot\tulos\Kuiskain-Windows.exe" $exe
Start-Process $exe; for ($i = 0; $i -lt 40 -and -not (Ikkuna); $i++) { Start-Sleep 1 }; Start-Sleep 2; Kuva '01_avaus'; Ok ([bool](Ikkuna)) "käyttöönotto aukesi ladatusta tiedostosta ($i s)"
Ok (Test-Path "$env:LOCALAPPDATA\Programs\Kuiskain\Kuiskain.exe") 'ohjelma asentui'
# 3. Käyttöönotto painikkeita painamalla
$puhe.SpeakAsync('Testing the microphone, one two three four five.') | Out-Null; Start-Sleep 2; Kuva '02_mikrofoni'; Start-Sleep 3
Ok (Paina 'Continue') 'vaihe 1: mikrofoni'
$r1 = Osa 'No key, on this computer' $RT; if ($r1) { $r1.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select() }; Start-Sleep 1; Kuva '03_tunnistustapa'
Ok (Paina 'Download model') 'mallin lataus alkoi'; Start-Sleep 3; Kuva '04_lataus'
Ok (Paina 'Continue' 150) 'vaihe 2: malli latautui sovelluksessa'; Kuva '05_kokeile'
$h = "$env:LOCALAPPDATA\Kuiskain\historia.jsonl"; function Odota-Sana($sana, $s) { $o = [Diagnostics.Stopwatch]::StartNew(); while ($o.Elapsed.TotalSeconds -lt $s) { if ((Test-Path $h) -and (Get-Content $h -Raw -Encoding utf8) -match $sana) { break }; Start-Sleep -Milliseconds 300 }; $o.Elapsed.TotalSeconds }
Sanele 'Hello, this is my first dictation.'; Rivi ("tieto  ensimmäinen teksti {0:N1} s" -f (Odota-Sana 'dictation' 120)); Start-Sleep 2; Kuva '06_kokeile_teksti'
Ok (Paina 'Done') 'vaihe 3: valmis'; Kuva '07_valmis'
# 4. Sanelu toiseen ohjelmaan
$f = "$R\muistio.txt"; Set-Content $f '' -NoNewline; $n = Start-Process notepad $f -PassThru; Start-Sleep 5; $w = (Get-Process notepad | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1).MainWindowHandle; [Nappi]::SetForegroundWindow($w) | Out-Null; Start-Sleep 1
function Teksti { [Nappi]::SetForegroundWindow($w) | Out-Null; Start-Sleep -Milliseconds 300; (New-Object -ComObject WScript.Shell).SendKeys('^s'); Start-Sleep 1; Get-Content $f -Raw -Encoding utf8 }      # tallennetaan ja luetaan tiedosto: Muistion kenttä ei näy testille kaikissa Windowsin versioissa
Set-Clipboard 'vanha leikepöytä'; Sanele 'The meeting starts at nine tomorrow morning.'; $aika = Odota-Sana 'tomorrow' 120; Start-Sleep 3; $palautui = (Get-Clipboard) -eq 'vanha leikepöytä'
$x = Teksti; Rivi ("tieto  Muistio {0:N1} s: {1}" -f $aika, $x); Kuva '08_muistio'; Ok ($x -match 'meeting' -and $x -match 'tomorrow') 'teksti tuli toiseen ohjelmaan'
Ok $palautui 'leikepöytä palautui'
Ctrl $true; Start-Sleep -Milliseconds 90; Ctrl $false; Start-Sleep -Milliseconds 700; $puhe.Speak('Hands free works too.'); Kuva '09_kadet_vapaana'; Start-Sleep -Milliseconds 400; Ctrl $true; Start-Sleep -Milliseconds 90; Ctrl $false; $null = Odota-Sana 'free' 120; Start-Sleep 3
$x = Teksti; Rivi "tieto  Muistio: $x"; Ok ($x -match 'free') 'kädet vapaana -tila'
Start-Process "$env:LOCALAPPDATA\Programs\Kuiskain\Kuiskain.exe"; Start-Sleep 3; Kuva '10_sanelut'
Copy-Item "$env:LOCALAPPDATA\Kuiskain\loki*" $R -ErrorAction SilentlyContinue
exit $script:V
