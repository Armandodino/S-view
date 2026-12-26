[CmdletBinding()]
param([Parameter(Mandatory=$true)][ValidatePattern('^(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})\.(0|[1-9][0-9]{0,3})$')][string]$Version)
$ErrorActionPreference = 'Stop'
$notes=Join-Path $PSScriptRoot "docs\versions\$Version.md"
if(-not (Test-Path -LiteralPath $notes -PathType Leaf)){throw "Préparez les notes dans docs\versions\$Version.md."}
$text=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Windows.iss') -Raw -Encoding UTF8
if($text -notmatch '#define Version "([0-9]+\.[0-9]+\.[0-9]+)"'){throw 'Version actuelle introuvable'}
$old=$Matches[1]
if([version]$Version -le [version]$old){throw "La version doit dépasser $old."}
$inputs=@{
    'Windows.iss'=@("#define Version ""$old""","#define Version ""$Version""")
    'app.manifest'=@("version=""$old.0""","version=""$Version.0""")
    'SView.cs'=@("Version(""$old.0"")","Version(""$Version.0"")")
    'Demarrage.txt'=@("S-view $old pour","S-view $Version pour")
}
$out=@{}
foreach($item in $inputs.GetEnumerator()){
    $path=Join-Path $PSScriptRoot $item.Key
    $body=Get-Content -LiteralPath $path -Raw -Encoding UTF8
    if(-not $body.Contains($item.Value[0])){throw "Version inattendue dans $path"}
    $out[$path]=$body.Replace($item.Value[0],$item.Value[1])
}
foreach($item in $out.GetEnumerator()){
    [IO.File]::WriteAllText($item.Key,$item.Value,[Text.UTF8Encoding]::new($true))
}
Write-Output "S-view $Version préparé. Lancez Compiler.ps1 et vérifiez les changements avant de créer la balise v$Version."
