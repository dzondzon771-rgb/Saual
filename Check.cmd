@echo off
setlocal
cd /d "%~dp0"
dotnet run --project "Saual.Tests\Saual.Tests.csproj" --configuration Release
if errorlevel 1 goto fail
echo All checks passed.
pause
exit /b 0
:fail
echo Check failed. See the first error above.
pause
exit /b 1
