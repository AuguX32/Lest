# Compare 3.0.0 et 3.1 compilees avec les memes options (DEBUG : aucune fermeture possible, reglages isoles). Usage : -V30 exe -V31 exe -Base dossier
param($V30,$V31,$Base)
$env:LEST_YES=$null; $env:LEST_SCOPE=$null; $env:LEST_LANGUES=$null; $env:LEST_MISEENPAGE=$null
function Prive($id){ [math]::Round((Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$id").WorkingSetPrivate/1MB,2) }
$plan=@(@('3.0.0',$V30,'fr','veilleur'),@('3.1',$V31,'fr','veilleur'),@('3.0.0',$V30,'fr','veilleur'),@('3.1',$V31,'fr','veilleur'),@('3.1',$V31,'ja','veilleur'),@('3.1',$V31,'ar','veilleur'),@('3.0.0',$V30,'fr','fenetre'),@('3.1',$V31,'fr','fenetre'),@('3.1',$V31,'ja','fenetre'),@('3.1',$V31,'ar','fenetre'))
$n=0; $t=foreach($x in $plan){ $n++; $d="$Base\mem$n"; New-Item -ItemType Directory -Force $d | Out-Null; $env:LEST_DATA=$d; $env:LEST_ID="mem$n"; $env:LEST_WINLANG=$x[2]
  $q=if($x[3] -eq 'veilleur'){Start-Process $x[1] '--discret' -PassThru}else{Start-Process $x[1] -PassThru}; $null=$q.Handle; [pscustomobject]@{V=$x[0];L=$x[2];M=$x[3];P=$q} }
Start-Sleep 15
foreach($x in $t){ $x.P.Refresh(); "{0,-5} {1} {2,-8} | RAM privee {3,6:N2} Mo | en place {4,6:N1} Mo | engagee {5,5:N1} Mo" -f $x.V,$x.L,$x.M,(Prive $x.P.Id),($x.P.WorkingSet64/1MB),($x.P.PrivateMemorySize64/1MB) }
$a=($t | ?{ $_.V -eq '3.0.0' -and $_.M -eq 'veilleur' })[0].P.Modules.ModuleName; $b=($t | ?{ $_.V -eq '3.1' -and $_.L -eq 'ar' -and $_.M -eq 'veilleur' }).P.Modules.ModuleName
"modules du veilleur : $($a.Count) en 3.0.0, $($b.Count) en 3.1 ; ajoutes : $(@($b | ?{ $a -notcontains $_ }) -join ', ') ; WPF ou JSON : $(@($b | ?{ $_ -match 'Presentation|wpfgfx|WindowsBase|System.Text.Json' }).Count)"
foreach($x in $t){ Get-CimInstance Win32_Process -Filter "ParentProcessId=$($x.P.Id)" | ?{ $_.Name -eq 'Lest.exe' } | %{ Stop-Process -Id $_.ProcessId }; if($x.P.HasExited){ "deja quitte : $($x.V) $($x.L) $($x.M) code $($x.P.ExitCode)" } else { Stop-Process -Id $x.P.Id } }
