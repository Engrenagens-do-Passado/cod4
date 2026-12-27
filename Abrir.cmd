@echo off
setlocal
pushd "%~dp0"
if not exist "private\app\Cod4.exe" goto missing
if not exist "private\level\level.json" goto missing
"private\app\Cod4.exe" "%CD%\private\level" --scene "%CD%\scene.json"
set "result=%ERRORLEVEL%"
if not "%result%"=="0" pause
popd
exit /b %result%
:missing
echo Pacote local ausente. Consulte o README.md.
pause
popd
exit /b 1
