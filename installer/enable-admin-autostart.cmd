@echo off
chcp 936 >nul
title Excalibur - enable admin autostart
net session >nul 2>&1
if errorlevel 1 (
  echo [X] Please right-click this file and choose "Run as administrator"
  pause
  exit /b 1
)
set "EXE=%LOCALAPPDATA%\Programs\Excαlibur\Excalibur.Agent.exe"
if not exist "%EXE%" (
  echo [X] Agent not found: %EXE%
  pause
  exit /b 1
)
echo [1/3] Creating scheduled task ExcaliburAgent (highest privileges)...
schtasks /Create /TN "ExcaliburAgent" /TR "\"%EXE%\" --minimized" /SC ONLOGON /RL HIGHEST /F >nul
if errorlevel 1 (
  echo [X] schtasks failed
  pause
  exit /b 1
)
echo [2/3] Stopping current agent...
taskkill /IM "Excalibur.Agent.exe" /F >nul 2>&1
timeout /t 2 >nul
echo [3/3] Starting elevated agent from the task...
schtasks /Run /TN "ExcaliburAgent" >nul
timeout /t 6 >nul
echo.
echo Done. Task:
schtasks /Query /TN "ExcaliburAgent" /FO LIST
echo.
echo If the fan presets still do nothing, report the output above.
pause
