@echo off
setlocal
pushd "%~dp0" || goto failed
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" -Launch
if errorlevel 1 goto failed
popd
exit /b 0
:failed
echo.
echo ARCHIVAR could not start. See the error above.
pause
exit /b 1
