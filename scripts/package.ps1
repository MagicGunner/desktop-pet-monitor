param([ValidateSet('win-x64','osx-arm64')][string]$Rid='win-x64',[ValidatePattern('^(dev|v?\d+\.\d+\.\d+([-+][0-9A-Za-z.-]+)?)$')][string]$Version='dev')
$ErrorActionPreference='Stop'
function Show-SmokeLog {
    $log=Join-Path $env:DESKTOPPET_DATA_DIR 'diagnostic.log'
    if(Test-Path -LiteralPath $log){Get-Content -LiteralPath $log -Tail 25 | Write-Host}
}
$root=Split-Path $PSScriptRoot -Parent
$out=Join-Path $root "artifacts/staging/$Version/$Rid"
dotnet publish "$root/src/DesktopPet.App" -c Release -r $Rid --self-contained true -o $out
if($LASTEXITCODE -ne 0){throw 'Publish failed'}
foreach($pet in 'ryoma-echizen','aozaki-aoko-edge','orbit'){
    $folder=Join-Path $out "assets/pets/$pet"
    $manifest=Get-Content -LiteralPath "$folder/pet.json" -Raw | ConvertFrom-Json
    foreach($action in $manifest.actions.PSObject.Properties){
        if(!$action.Value.frames){throw "Missing frames in $pet / $($action.Name)"}
        foreach($frame in ($action.Value.frames | Sort-Object -Unique)){
            if(!(Test-Path -LiteralPath (Join-Path $folder $frame) -PathType Leaf)){throw "Missing $pet / $frame"}
        }
    }
}
Copy-Item "$root/LICENSE","$root/docs/DISTRIBUTION.md" $out
$docs=New-Item -ItemType Directory -Force (Join-Path $out 'docs')
Copy-Item "$root/README.md" $out
foreach($name in 'EMAIL','REMINDERS','PRIVACY','RELEASE-NOTES','ACCEPTANCE'){
    Copy-Item -LiteralPath "$root/docs/$name.md" -Destination $docs.FullName
}
$assets=Get-Content "$root/src/DesktopPet.App/obj/project.assets.json" -Raw | ConvertFrom-Json
$packages=$assets.packageFolders.PSObject.Properties.Name | Select-Object -First 1
foreach($library in $assets.libraries.PSObject.Properties){
    if($library.Value.type -ne 'package'){continue}
    $destination=Join-Path $out ('ThirdParty/'+$library.Name.Replace('/','_'))
    New-Item -ItemType Directory -Force $destination | Out-Null
    foreach($file in $library.Value.files){
        if($file -match '(?i)(license|notice|copying|\.nuspec$)'){
            $source=Join-Path $packages ($library.Value.path+'/'+$file)
            if(Test-Path -LiteralPath $source -PathType Leaf){Copy-Item -LiteralPath $source -Destination (Join-Path $destination ($file.Replace('/','_')))}
        }
    }
}
if($Rid.StartsWith('osx')){
    $bundle=Join-Path $root 'artifacts/DesktopPetMonitor.app/Contents'
    New-Item -ItemType Directory -Force "$bundle/MacOS","$bundle/Resources" | Out-Null
    Copy-Item "$out/*" "$bundle/MacOS" -Recurse -Force
    @'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict><key>CFBundleName</key><string>DesktopPet Monitor</string><key>CFBundleIdentifier</key><string>io.desktoppet.monitor</string><key>CFBundleExecutable</key><string>DesktopPet.App</string><key>CFBundlePackageType</key><string>APPL</string><key>CFBundleVersion</key><string>0.1.0</string><key>NSHighResolutionCapable</key><true/><key>LSUIElement</key><true/></dict></plist>
'@.Replace('<string>0.1.0</string>',('<string>'+$(if($Version -eq 'dev'){'0.8.0'}else{$Version.TrimStart('v')})+'</string>')) | Set-Content "$bundle/Info.plist"
    chmod +x "$bundle/MacOS/DesktopPet.App"
    & "$bundle/MacOS/DesktopPet.App" --self-test
    if($LASTEXITCODE -ne 0){throw 'macOS executable smoke test failed'}
    $oldDataDirectory=$env:DESKTOPPET_DATA_DIR
    try{$env:DESKTOPPET_DATA_DIR=Join-Path $root "artifacts/smoke/$Rid"; & "$bundle/MacOS/DesktopPet.App" --smoke-ui; if($LASTEXITCODE -ne 0){Show-SmokeLog; throw 'macOS GUI startup smoke test failed'}}finally{$env:DESKTOPPET_DATA_DIR=$oldDataDirectory}
    ditto -c -k --sequesterRsrc --keepParent "$root/artifacts/DesktopPetMonitor.app" "$root/artifacts/DesktopPetMonitor-$Version-macos-arm64.zip"
}else{
    $probe=Start-Process -FilePath "$out/DesktopPet.App.exe" -ArgumentList '--self-test' -WindowStyle Hidden -Wait -PassThru
    if($probe.ExitCode -ne 0){throw 'Windows executable smoke test failed'}
    $oldDataDirectory=$env:DESKTOPPET_DATA_DIR
    try{$env:DESKTOPPET_DATA_DIR=Join-Path $root "artifacts/smoke/$Rid"; $probe=Start-Process -FilePath "$out/DesktopPet.App.exe" -ArgumentList '--smoke-ui' -WindowStyle Hidden -Wait -PassThru; if($probe.ExitCode -ne 0){Show-SmokeLog; throw ('Windows GUI startup smoke test failed (exit '+$probe.ExitCode+')')}}finally{$env:DESKTOPPET_DATA_DIR=$oldDataDirectory}
    Compress-Archive "$out/*" "$root/artifacts/DesktopPetMonitor-$Version-win-x64.zip" -Force
}
$suffix=if($Rid -eq 'osx-arm64'){'macos-arm64'}else{$Rid}
$archive=Join-Path $root "artifacts/DesktopPetMonitor-$Version-$suffix.zip"
$hash=(Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($archive))" | Set-Content "$archive.sha256" -Encoding utf8
