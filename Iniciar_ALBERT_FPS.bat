@echo off
setlocal
title ALBERT FPS Optimizer - Inicializador

set "APP_EXE=%~dp0release\win-x64\ALBERT_FPS_Optimizer.exe"
if not exist "%APP_EXE%" set "APP_EXE=%~dp0release\win-x64-self-contained\ALBERT_FPS_Optimizer.exe"
if not exist "%APP_EXE%" set "APP_EXE=%~dp0src\AlbertFpsOptimizer\bin\Release\net8.0-windows\ALBERT_FPS_Optimizer.exe"

if not exist "%APP_EXE%" (
    echo [*] Compilando ALBERT FPS Optimizer pela primeira vez...
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build_release.ps1"
    set "APP_EXE=%~dp0release\win-x64\ALBERT_FPS_Optimizer.exe"
)

if not exist "%APP_EXE%" (
    echo [ERRO] Nao foi possivel localizar ou compilar ALBERT_FPS_Optimizer.exe.
    pause
    exit /b 1
)

if /i "%~1"=="--shortcut" goto MAKE_SHORTCUT

powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%APP_EXE%'"
exit /b 0

:MAKE_SHORTCUT
set "ICO_PATH=%~dp0ALBERT FPS.ico"
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ws = New-Object -ComObject WScript.Shell; $lnk = $ws.CreateShortcut([Environment]::GetFolderPath('Desktop') + '\ALBERT FPS Optimizer.lnk'); $lnk.TargetPath = '%APP_EXE%'; $lnk.WorkingDirectory = '%~dp0'; if(Test-Path '%ICO_PATH%'){ $lnk.IconLocation = '%ICO_PATH%,0' }; $lnk.Description = 'ALBERT FPS Optimizer - CLI 3D Seguro para Roblox'; $lnk.Save()"
echo [OK] Atalho ALBERT FPS Optimizer criado na Area de Trabalho com ALBERT FPS.ico!
exit /b 0
