@echo off
setlocal
cd /d "%~dp0" || exit /b 1
for /f "tokens=2" %%v in ('findstr /b "m_EditorVersion:" ProjectSettings\ProjectVersion.txt') do set "VERSION=%%v"
if not "%~1"=="" set "UNITY_EDITOR=%~1"
if not defined UNITY_EDITOR set "UNITY_EDITOR=%ProgramFiles%\Unity\Hub\Editor\%VERSION%\Editor\Unity.exe"
if not exist "%UNITY_EDITOR%" set "UNITY_EDITOR=E:\D\Edinstvo2\%VERSION%\Editor\Unity.exe"
if not exist "%UNITY_EDITOR%" (
    echo Unity %VERSION% not found. Pass the full path to Unity.exe as the first argument.
    exit /b 2
)
if not exist Logs mkdir Logs
echo Close this project in Unity before running the script.
echo Building Windows x64 with "%UNITY_EDITOR%"
"%UNITY_EDITOR%" -batchmode -quit -projectPath "%CD%" -buildTarget Win64 -executeMethod WindowsBuild.Build -logFile "%CD%\Logs\Build-Windows.log"
if errorlevel 1 (
    echo Build failed. See Logs\Build-Windows.log
    exit /b 1
)
if not exist "Builds\Windows\CyberpunkRunner.exe" exit /b 1
echo Ready: "%CD%\Builds\Windows\CyberpunkRunner.exe"
