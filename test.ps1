$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    & .\build.ps1
    $dir=Join-Path ([IO.Path]::GetTempPath()) ('ScreenTime-test-'+[Guid]::NewGuid())
    New-Item -ItemType Directory -Path $dir | Out-Null
    $proc=Start-Process -FilePath (Join-Path $PSScriptRoot 'ScreenTime.exe') -ArgumentList '--test',('"{0}"' -f $dir) -WindowStyle Hidden -PassThru
    if(!$proc.WaitForExit(30000)){throw "Test timed out. Output: $dir"}
    if($proc.ExitCode -ne 0 -or !(Test-Path "$dir\ok.txt")){
        if(Test-Path "$dir\error.txt"){Get-Content "$dir\error.txt"}
        throw "Test failed. Output: $dir"
    }
    $data=Get-Content "$dir\sample.json" -Raw | ConvertFrom-Json
    foreach($field in $data.PSObject.Properties){
        if($field.Value -isnot [int] -and $field.Value -isnot [long]){throw 'Unexpected non-numeric field'}
    }
    if($data.active -ne ($data.study+$data.entertainment+$data.game+$data.other)){throw 'Incorrect total'}
    Write-Host "Tests passed. Output: $dir"
} finally { Pop-Location }
