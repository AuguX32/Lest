# Compare le veilleur et la fenetre de deux versions compilees avec les memes options (crochets de test, aucune fermeture possible).
param($V2,$V3,$Base)
$env:LEST_YES=$null
function Prive($id){ [math]::Round((Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$id").WorkingSetPrivate/1MB,1) }
$t=foreach($v in 'V2','V3'){ foreach($m in '--discret','fenetre'){ $d="$Base\mem-$v-$($m.Trim('-'))"; New-Item -ItemType Directory -Force $d | Out-Null
  $env:LEST_DATA=$d; $env:LEST_ID="mem$v$m"; $exe=(Get-Variable $v).Value
  $q=if($m -eq '--discret'){Start-Process $exe $m -PassThru}else{Start-Process $exe -PassThru}; [pscustomobject]@{V=$v;M=$m;P=$q} } }
Start-Sleep 12
foreach($x in $t){ $x.P.Refresh(); "{0} {1,-10} RAM privee {2,5} Mo | en place {3:N1} Mo | engagee {4:N1} Mo" -f $x.V,$x.M.Trim('-'),(Prive $x.P.Id),($x.P.WorkingSet64/1MB),($x.P.PrivateMemorySize64/1MB) }
$w=($t | ?{ $_.V -eq 'V3' -and $_.M -eq '--discret' }).P; $mods=$w.Modules.ModuleName
"modules WPF dans le veilleur V3 : " + @($mods | ?{ $_ -match 'Presentation|wpfgfx|WindowsBase|WindowsCodecs|System.Text.Json' }).Count + " (sur $($mods.Count) modules)"
foreach($x in $t){ Get-CimInstance Win32_Process -Filter "ParentProcessId=$($x.P.Id)" | ?{ $_.Name -eq 'Lest.exe' } | %{ Stop-Process -Id $_.ProcessId }; Stop-Process -Id $x.P.Id }
