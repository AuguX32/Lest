# Un scenario isole : processus jetables, zone, donnees et cle Steam propres. Exige une version compilee avec les crochets de test (DEBUG).
param($Exe,$Factice,$Base,$Nom,[string]$Applis,$Mode,[string]$Fermees,[int]$Animations)
$z="$Base\$Nom\zone"; $d="$Base\$Nom\donnees"; New-Item -ItemType Directory -Force $z,$d,"$Base\$Nom\hors" | Out-Null
Add-Type 'using System;using System.Runtime.InteropServices;public class M{[DllImport("kernel32")]static extern bool GetProcessInformation(IntPtr h,int k,out uint v,int s);public static uint Prio(IntPtr h){uint v;GetProcessInformation(h,0,out v,4);return v;}}'
$p=[ordered]@{}
foreach($a in $Applis -split ','){ $f=if($a -eq 'jeu'){"$z\steamapps\common\jeu\jeu.exe"}elseif($a -eq 'hors'){"$Base\$Nom\hors\hors.exe"}else{"$z\$a\$a.exe"}
  New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null; Copy-Item $Factice $f -Force; $p[$a]=Start-Process $f -PassThru; $null=$p[$a].Handle }
$k="HKCU:\Software\LestTest-$Nom"; New-Item $k -Force | Out-Null; Set-ItemProperty $k RunningAppID 0 -Type DWord
$env:LEST_DATA=$d;$env:LEST_ID=$Nom;$env:LEST_SCOPE=$z;$env:LEST_STEAMKEY="Software\LestTest-$Nom";$env:LEST_YES='1'
function Miens { Get-CimInstance Win32_Process -Filter "Name='Lest.exe'" | ?{ $_.ExecutablePath -eq $Exe } }
$moi=@(); $sw=[Diagnostics.Stopwatch]::StartNew(); $r=@()
if($Mode -eq 'jeu'){
  $v=Start-Process $Exe '--discret' -PassThru; $moi+=$v.Id; Start-Sleep 3
  Set-ItemProperty $k RunningAppID 730 -Type DWord; Start-Sleep 1
  while($sw.Elapsed.TotalSeconds -lt 38 -and (Miens | ?{ $_.ParentProcessId -eq $v.Id })){ Start-Sleep -Milliseconds 400 }
} else { $v=Start-Process $Exe '--liberer' -PassThru; $moi+=$v.Id; Start-Sleep 13; $moi+=(Miens | ?{ $_.ParentProcessId -eq $v.Id }).ProcessId }
$closed=($p.Keys | ?{ $p[$_].HasExited }) -join ','
$anim=@(Get-Content "$d\animation.txt" -EA 0).Count
$ok=($closed -eq $Fermees) -and ($anim -eq $Animations)
"[{0}] {1} | fermees: {2} (attendu {3}) | animations: {4} (attendu {5})" -f $(if($ok){'OK'}else{'ECHEC'}),$Nom,$closed,$Fermees,$anim,$Animations
if($p.Contains('garde')){ "      garde pendant le jeu: priorite $([M]::Prio($p.garde.Handle))"; Set-ItemProperty $k RunningAppID 0 -Type DWord; Start-Sleep 1; "      garde apres: priorite $([M]::Prio($p.garde.Handle)), trace effacee: $(-not (Test-Path "$d\allegees.txt"))" }
foreach($i in $moi){ Stop-Process -Id $i -EA 0 }; foreach($a in $p.Keys){ if(-not $p[$a].HasExited){ Stop-Process -Id $p[$a].Id } }; Remove-Item $k -Recurse
