@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0" || exit /b 1
set "loader=Loader.exe"
if not exist "%loader%" set "loader=ExileCore2.exe"
if not exist "%loader%" (
  echo Bitte neben die Loader.exe legen oder den Loader-Dateinamen anpassen.
  pause
  exit /b 1
)
where git.exe >nul 2>nul || goto failed
set "ehTemp=%TEMP%\EquipmentHelper-%RANDOM%-%RANDOM%"
mkdir "%ehTemp%" || goto failed
git.exe clone --quiet --depth 1 --branch main https://github.com/EfekTzZZ/EquipmentHelper.git "%ehTemp%\repo" || goto failed
powershell.exe -NoProfile -Command ^
 "$ErrorActionPreference='Stop'; $tmp=$env:ehTemp; $zip=Join-Path $tmp 'repo\EquipmentHelper.zip';" ^
 "$hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash; if($hash -ne ((Get-Content -LiteralPath (Join-Path $tmp 'repo\SHA256SUMS') -Raw) -split '\s+')[0]){throw 'SHA256 mismatch'};" ^
 "$dir='Plugins\Compiled\EquipmentHelper'; $unpack=Join-Path $tmp 'stage'; Expand-Archive -LiteralPath $zip -DestinationPath $unpack;" ^
 "$src=Join-Path $unpack $dir; $names=@('EquipmentHelper.deps.json','EquipmentHelper.dll'); New-Item -ItemType Directory -Force -Path $dir | Out-Null;" ^
 "$changed=@(); foreach($n in $names){$f=Join-Path $src $n; $d=Join-Path $dir $n; if(!(Test-Path -LiteralPath $f)){throw 'Missing file'}; if(!(Test-Path -LiteralPath $d) -or (Get-FileHash -LiteralPath $d).Hash -ne (Get-FileHash -LiteralPath $f).Hash){$changed+=$n}};" ^
 "if($changed.Count){$bak=Join-Path $env:LOCALAPPDATA ('EquipmentHelper\Backup\'+[guid]::NewGuid().ToString()); New-Item -ItemType Directory -Path $bak -Force | Out-Null; foreach($n in $changed){$d=Join-Path $dir $n; if(Test-Path -LiteralPath $d){Copy-Item -LiteralPath $d -Destination $bak}};" ^
 "$done=@(); try{foreach($n in $changed){$d=Join-Path $dir $n; $done+=$n; Copy-Item -LiteralPath (Join-Path $src $n) -Destination $d -Force}}catch{foreach($n in $done){$old=Join-Path $bak $n; $d=Join-Path $dir $n; if(Test-Path -LiteralPath $old){Copy-Item -LiteralPath $old -Destination $d -Force}elseif(Test-Path -LiteralPath $d){Remove-Item -LiteralPath $d}};throw}; Write-Host 'EquipmentHelper aktualisiert.'}else{Write-Host 'EquipmentHelper aktuell.'}"
if errorlevel 1 goto failed
rmdir /s /q "%ehTemp%"
start "" "%~dp0%loader%"
exit /b 0
:failed
echo Update fehlgeschlagen. Git fuer Windows, GitHub-Zugang und geschlossenen Loader pruefen.
echo ExileCore2 wurde nicht gestartet.
pause
exit /b 1
