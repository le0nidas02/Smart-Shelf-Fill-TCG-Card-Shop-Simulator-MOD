@echo off
rem Builds Smart Shelf Fill. Double-click is enough.
rem 1. Runs all automated tests. If one fails, the mod is NOT built.
rem 2. Builds the mod. The installable ZIP is written to dist\
cd /d "%~dp0"

echo ===== 1/2: Tests =====
dotnet test "SmartShelfFill.Tests\SmartShelfFill.Tests.csproj" -c Release
if not "%ERRORLEVEL%"=="0" (
  echo.
  echo *** TESTS FAILED - the mod was NOT built. See the details above. ***
  pause
  exit /b 1
)

echo.
echo ===== 2/2: Build =====
dotnet build "SmartShelfFill\SmartShelfFill.csproj" -c Release
if not "%ERRORLEVEL%"=="0" (
  echo.
  echo *** BUILD FAILED - see the details above. ***
  pause
  exit /b 1
)

echo.
echo Done. The package is in: %~dp0dist\
pause
