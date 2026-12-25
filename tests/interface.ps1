# Langues dans la vraie interface (version compilee avec DEBUG). Ne ferme rien. Quatre parties independantes en parallele :
# detection/repli/selecteur, puis mise en page, polices, sens de lecture et accessibilite de toutes les langues.
param($Exe,$Base,[string]$Captures='en,de,ja,ar')
$codes=[regex]::Matches([regex]::Match([IO.File]::ReadAllText("$PSScriptRoot\..\src\Lang.cs"),'Codes = \{(.*?)\}','Singleline').Groups[1].Value,'"([\w-]+)"') | %{ $_.Groups[1].Value }
$i="$Base\captures"; New-Item -ItemType Directory -Force $i | Out-Null; $env:LEST_SCOPE=$null; $env:LEST_YES=$null; $env:LEST_WINLANG='fr-FR'; $env:LEST_SHOTLANGS=$Captures; $sw=[Diagnostics.Stopwatch]::StartNew()
$runs=foreach($n in 0..3){ $d="$Base\donnees$n"; New-Item -ItemType Directory -Force $d | Out-Null; Remove-Item "$d\*.txt","$d\*.json" -EA 0; $env:LEST_DATA=$d; $env:LEST_ID="langues$n"
  if($n){ $env:LEST_LANGUES=$null; $env:LEST_MISEENPAGE=$i; $env:LEST_ONLY=(0..($codes.Count-1) | ?{ $_%3 -eq $n-1 } | %{ $codes[$_] }) -join ',' } else { $env:LEST_LANGUES='1'; $env:LEST_MISEENPAGE=$null }
  $q=Start-Process $Exe -PassThru; $null=$q.Handle; [pscustomobject]@{P=$q;D=$d} }
foreach($r in $runs){ if(-not $r.P.WaitForExit(120000)){ "ECHEC delai depasse"; Stop-Process -Id $r.P.Id }; "--- code $($r.P.ExitCode)"; Get-Content "$($r.D)\langues.txt" -Encoding UTF8 }
Get-CimInstance Win32_Process -Filter "Name='Lest.exe'" | ?{ $_.ExecutablePath -eq $Exe } | %{ Stop-Process -Id $_.ProcessId }
'--- veilleur (icone et langue relues a chaque changement)'; Get-Content "$Base\donnees0\tray.txt" -EA 0; "$([int]$sw.Elapsed.TotalSeconds) s"
