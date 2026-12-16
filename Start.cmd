@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0" || exit /b 1
powershell.exe -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File ".\scripts\Start.ps1"
if errorlevel 1 (
    echo.
    echo Не удалось запустить HomeMenu. Проверьте подключение к интернету и сообщение выше.
    pause
    popd
    exit /b 1
)
popd
