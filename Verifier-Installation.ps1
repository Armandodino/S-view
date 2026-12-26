[CmdletBinding()]
param([string]$AncienneVersion)
$ErrorActionPreference="Stop"
$native=Join-Path $PSScriptRoot 'native'
$setup=(Get-Item -LiteralPath (Join-Path $native 'S-view-Setup-x64.exe')).FullName
$work=(New-Item -ItemType Directory -Path (Join-Path $native ("verification-"+[Guid]::NewGuid().ToString('N').Substring(0,8)))).FullName
$test=Join-Path $work 'S-view test'
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
function Invoke-PortableSetup([string]$Exe,[string]$Label) {
    $log=Join-Path $work ($Label+'.log')
    $options=@('/VERYSILENT','/SUPPRESSMSGBOXES','/PORTABLE=1','/NOICONS','/NORESTART','/SP-',('/DIR="'+$test+'"'),('/LOG="'+$log+'"'))
    $process=Start-Process -FilePath $Exe -ArgumentList $options -WindowStyle Hidden -Wait -PassThru
    if($process.ExitCode -ne 0) {
        if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Tail 12}
        throw "Échec du Setup $Label, code $($process.ExitCode)"
    }
}
try {
    $env:TEMP=(New-Item -ItemType Directory -Path (Join-Path $work "temp")).FullName
    $env:TMP=$env:TEMP
    if($AncienneVersion){
        $source=(Get-Item -LiteralPath $AncienneVersion).FullName
        if((Split-Path -Leaf $source) -eq 'S-view.exe'){
            New-Item -ItemType Directory -Path $test | Out-Null
            Copy-Item -LiteralPath $source -Destination $test
        } else { Invoke-PortableSetup $source 'avant' }
        $before=[Reflection.AssemblyName]::GetAssemblyName((Join-Path $test 'S-view.exe')).Version
        Write-Output "Version initiale $before"
    }
    Invoke-PortableSetup $setup 'apres'
    foreach($name in @('S-view.exe','Demarrage.txt')) {
        $original=if($name -eq 'S-view.exe'){Join-Path $native $name}else{Join-Path $PSScriptRoot $name}
        $installed=Join-Path $test $name
        if((Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath $original).Hash){throw "Différence après installation de $name"}
    }
    $version=[Reflection.AssemblyName]::GetAssemblyName((Join-Path $test 'S-view.exe')).Version
    if($AncienneVersion -and $before -ge $version){throw 'La mise à niveau a échoué'}
    foreach($tool in 'OfflineTests.exe','WindowTest.exe','UpdateTests.exe'){
        Copy-Item -LiteralPath (Join-Path $native $tool) -Destination $test
    }
    Push-Location -LiteralPath $test
    try {
        & .\OfflineTests.exe
        if($LASTEXITCODE -ne 0){throw 'Connecteurs'}
        & .\WindowTest.exe
        if($LASTEXITCODE -ne 0){throw 'Fenêtres'}
        & .\UpdateTests.exe $setup
        if($LASTEXITCODE -ne 0){throw 'Mises à jour'}
    } finally {Pop-Location}
    Write-Output "OK - installation isolée de S-view $version et vérification des fichiers installés."
} finally {
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
}
