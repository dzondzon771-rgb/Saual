@echo off
setlocal
cd /d "%~dp0"
title Saual
where dotnet >nul 2>nul
if errorlevel 1 goto need_sdk
dotnet --list-sdks | findstr /B /C:"8." /C:"9." /C:"10." /C:"11." >nul
if errorlevel 1 goto need_sdk
set "SAUAL_OPEN=1"
echo Saual - Starting the local application...
echo Keep this window open. To stop, press Ctrl+C.
dotnet run --project "Saual\Saual.csproj" --no-launch-profile --configuration Release
if errorlevel 1 goto failed
exit /b 0

:need_sdk
echo Please install the .NET 8 SDK from Microsoft:
echo https://dotnet.microsoft.com/download/dotnet/8.0
pause
exit /b 1

:failed
echo Check that the .NET 8 SDK is installed and NuGet is reachable for the first run.
echo See README.md
pause
exit /b 1
