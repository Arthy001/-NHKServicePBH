@echo off
setlocal enabledelayedexpansion

echo ========================================================
echo   NHKService Setup Builder
echo ========================================================
echo.

:: 1. Find MSBuild
set "MSBUILD_PATH="
if exist "%ProgramFiles%\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" (
    set "MSBUILD_PATH=%ProgramFiles%\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe"
) else if exist "%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe" (
    set "MSBUILD_PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe"
)

if "%MSBUILD_PATH%"=="" (
    echo [ERROR] MSBuild not found! Please ensure Visual Studio 2022 is installed.
    pause
    exit /b 1
)

:: 2. Build Release NHKService
echo [1/2] Building NHKService (Release)...
"%MSBUILD_PATH%" "..\NHKService.sln" /p:Configuration=Release /v:minimal
if %errorlevel% neq 0 (
    echo [ERROR] Build failed!
    pause
    exit /b %errorlevel%
)
echo [OK] NHKService built successfully.
echo.

:: 3. Find Inno Setup Compiler (ISCC.exe)
set "ISCC_PATH="
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" (
    set "ISCC_PATH=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
) else if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" (
    set "ISCC_PATH=%ProgramFiles%\Inno Setup 6\ISCC.exe"
) else if exist "%ProgramFiles(x86)%\Inno Setup 5\ISCC.exe" (
    set "ISCC_PATH=%ProgramFiles(x86)%\Inno Setup 5\ISCC.exe"
) else (
    where iscc >nul 2>&1
    if !errorlevel! equ 0 (
        for /f "delims=" %%i in ('where iscc') do set "ISCC_PATH=%%i"
    )
)

if "%ISCC_PATH%"=="" (
    echo [NOTICE] Inno Setup is not installed on this machine.
    echo Please download and install Inno Setup 6 from:
    echo https://jrsoftware.org/isdl.php
    echo.
    echo After installing, run this script again or open:
    echo %~dp0NHKService_Setup.iss directly in Inno Setup Compiler.
    echo.
    pause
    exit /b 0
)

:: 4. Compile Installer
echo [2/2] Compiling Installer using Inno Setup...
"%ISCC_PATH%" "%~dp0NHKService_Setup.iss"
if %errorlevel% neq 0 (
    echo [ERROR] Inno Setup compilation failed!
    pause
    exit /b %errorlevel%
)

echo.
echo ========================================================
echo   Setup created successfully!
echo   Location: %~dp0Output\NHKService_Setup.exe
echo ========================================================
echo.
pause
