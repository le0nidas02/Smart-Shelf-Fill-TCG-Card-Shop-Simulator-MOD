@echo off
rem Runs all automated tests (no game needed). Double-click is enough.
cd /d "%~dp0"
dotnet test "SmartShelfFill.Tests\SmartShelfFill.Tests.csproj" -c Release --logger "console;verbosity=normal"
set RESULT=%ERRORLEVEL%
echo.
if not "%RESULT%"=="0" (
  echo *** TESTS FAILED - see above ***
) else (
  echo All tests passed.
)
pause
exit /b %RESULT%
