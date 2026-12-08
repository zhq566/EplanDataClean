# Run with 32-bit Windows PowerShell after building Release.
$ErrorActionPreference='Stop'
if ([IntPtr]::Size -ne 4) { throw 'Jet requires a 32-bit process' }
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\bin\Release\EplanCleanner.exe"))
$t=$a.GetType('EplanCleanner.FilesProcess'); $flags=[Reflection.BindingFlags]'Static,NonPublic'; $instance=[Reflection.BindingFlags]'Instance,NonPublic'
$tmp=Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
[string[]]$roots=@('parts','macro','image','doc') | ForEach-Object { (New-Item -ItemType Directory -Path "$tmp\$_" -Force).FullName }
function Scan { $args2=New-Object object[] 2; $args2[0]=$roots; $args2[1]=[string[]]@("$tmp\image\plugin"); $t.GetMethod('Scan',$flags).Invoke($null,$args2) }
function Check($condition,$message){if(!$condition){throw $message}}
try {
 foreach($id in 1,2){$conn="Provider=Microsoft.Jet.OLEDB.4.0;Data Source=$tmp\parts\$id.mdb"; $cat=New-Object -ComObject ADOX.Catalog; $cat.Create($conn); $db=$cat.ActiveConnection
 foreach($sql in @('CREATE TABLE tblpart (graphicmacro TEXT,groupsymbolmacro TEXT,picturefile TEXT)','CREATE TABLE tblQuerytext (qtext TEXT)')){ $null=$db.Execute($sql) }
 if($id -eq 1){$null=$db.Execute('INSERT INTO tblQuerytext VALUES (''$(MD_DOCUMENTS)\KEEP.PDF'')')}else{$null=$db.Execute('INSERT INTO tblpart (picturefile) VALUES (''$(MD_IMG)\used.png'')')};$db.Close();$cat=$null }
 $null=New-Item -ItemType Directory "$tmp\image\plugin"; foreach($name in @('doc\keep.pdf','image\used.png','image\plugin\logo.png','image\unknown.png')){[IO.File]::WriteAllText("$tmp\$name",'test')}
 $items=@(Scan); Check ($items.Count -eq 4) 'Unexpected preview size'; $candidates=@($items|Where-Object {$_.GetType().GetField('Candidate',$instance).GetValue($_)}); Check ($candidates.Count -eq 1) 'Unexpected candidate count'; $item=$candidates[0]; $original=$item.GetType().GetField('Path',$instance).GetValue($item); Check ($original -eq "$tmp\image\unknown.png" -and (Test-Path $original)) 'Wrong candidate or destructive preview'
 $null=$t.GetMethod('Isolate',$flags).Invoke($null,@($item.PSObject.BaseObject)); Check (!(Test-Path $original)) 'Isolation failed'; $vault=$t.GetField('Vault',$flags).GetValue($null);$entry=Get-ChildItem $vault -Directory | Where-Object { [IO.File]::ReadAllText("$($_.FullName)\original.txt") -eq $original } | Select-Object -First 1
 [IO.File]::WriteAllText($original,'conflict');$blocked=$false;try{$null=$t.GetMethod('Restore',$flags).Invoke($null,@($entry.FullName))}catch{$blocked=$true};Check ($blocked -and [IO.File]::ReadAllText($original) -eq 'conflict') 'Restore overwrote a file';[IO.File]::Delete($original);$null=$t.GetMethod('Restore',$flags).Invoke($null,@($entry.FullName));Check ([IO.File]::ReadAllText($original) -eq 'test') 'Restore mismatch';[IO.Directory]::Delete($entry.FullName,$true)
 [IO.File]::WriteAllText("$tmp\parts\bad.mdb",'invalid');$blocked=$false;try{$null=Scan}catch{$blocked=$true};Check $blocked 'Bad database was ignored';'PASS: multi-MDB, PDF/case, plugin protection, unknown image, preview, isolation, restore conflict, corrupt MDB'
} finally { if(Test-Path $tmp){Remove-Item -LiteralPath $tmp -Recurse -Force} }
