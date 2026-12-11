@echo off
echo ========================================================
echo   Building NHKService Setup (.msi / setup.exe)
echo ========================================================
echo.

set "DEVENV=C:\Program Files\Microsoft Visual Studio\2022\Community\Common7\IDE\devenv.com"

if not exist "%DEVENV%" (
    echo [ERROR] Visual Studio 2022 not found at:
    echo "%DEVENV%"
    pause
    exit /b 1
)

echo Building NHKService.sln in Release mode...
"%DEVENV%" "%~dp0..\NHKService.sln" /build Release

if %errorlevel% neq 0 (
    echo.
    echo [ERROR] Build failed! Check the output above.
    pause
    exit /b %errorlevel%
)

echo.
echo ========================================================
echo   Build completed successfully!
echo   Installer files:
echo   - %~dp0Release\setup.exe
echo   - %~dp0Release\NHKServiceSetup.msi
echo ========================================================
echo.
pause
