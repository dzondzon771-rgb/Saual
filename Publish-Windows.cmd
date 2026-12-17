@echo off
setlocal
cd /d "%~dp0"
echo Creating the 64-bit Windows build. The first build requires Internet access.
dotnet publish "Saual\Saual.csproj" -c Release -r win-x64 --self-contained true -o "%~dp0Windows-x64"
if errorlevel 1 goto fail
echo Ready. Copy the entire Windows-x64 folder. Open Saual.exe to start.
pause
exit /b 0
:fail
echo Build failed. Check the .NET SDK and NuGet connection.
pause
exit /b 1
