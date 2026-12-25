# Les cinq scenarios de fermeture de 3.0.0, en parallele, chacun dans une autre langue : la langue ne doit rien changer a ce qui se ferme.
param($Exe,$Factice,$Base)
[Console]::OutputEncoding=[Text.Encoding]::UTF8
$plan=@(@('reussite-auto','slack,jeu,hors','jeu','slack',1,'en-US'),@('reussite-question','slack,doute,winnormal,jeu,hors','jeu','slack,doute,winnormal',1,'de-DE'),@('reussite-manuelle','slack,doute,jeu,hors','main','slack,doute',1,'ja-JP'),@('travail-non-enregistre','slack,doute,winsave,garde,jeu,hors','jeu','slack,doute',0,'ar-SA'),@('rien-a-fermer','jeu,hors','jeu','',0,'fr-FR'))
$jobs=foreach($x in $plan){ $env:LEST_WINLANG=$x[5]; $o="$Base\$($x[0]).txt"; $a="-NoProfile -ExecutionPolicy Bypass -File `"$PSScriptRoot\scenario.ps1`" -Exe `"$Exe`" -Factice `"$Factice`" -Base `"$Base`" -Nom $($x[0]) -Applis `"$($x[1])`" -Mode $($x[2]) -Fermees `"$($x[3])`" -Animations $($x[4])"
  $q=Start-Process powershell $a -PassThru -WindowStyle Hidden -RedirectStandardOutput $o; $null=$q.Handle; [pscustomobject]@{P=$q;O=$o;L=$x[5];N=$x[0]} }
foreach($j in $jobs){ if(-not $j.P.WaitForExit(90000)){ 'ECHEC delai' }; "$($j.L) : $((Get-Content $j.O) -join "`n")"; $s="$Base\$($j.N)\donnees\statut.txt"; if(Test-Path $s){ "      message affiche : $(Get-Content $s -Encoding UTF8)" } }
