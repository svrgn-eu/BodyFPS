@echo off
setlocal enabledelayedexpansion

echo ===================================================
echo [BodyFPS] Executing Godot 4.7 Mono Build Pipeline
echo ===================================================

pushd "%~dp0.."

if not exist "src\.fgvm-version" (
    echo [ERROR] src\.fgvm-version not found!
    popd
    exit /b 1
)

set /p GODOT_VERSION=<src\.fgvm-version
if "%GODOT_VERSION%"=="" (
    echo [ERROR] src\.fgvm-version is empty!
    popd
    exit /b 1
)

echo [1/5] Running Unit Tests (Release)...
dotnet test "src\Runtime.sln" -c Release --verbosity normal
if %errorlevel% neq 0 (
    echo [ERROR] Unit tests failed!
    popd
    exit /b %errorlevel%
)

pushd "src\Runtime"

echo [2/5] Activating Godot %GODOT_VERSION% via fgvm...
call fgvm set %GODOT_VERSION%
if %errorlevel% neq 0 (
    echo [ERROR] fgvm failed to activate version %GODOT_VERSION%
    popd
    popd
    exit /b %errorlevel%
)

echo [3/5] Running Headless Asset Import Pass...
call fgvm godot --attached --project --args "--headless --editor --quit"
if %errorlevel% neq 0 (
    echo [ERROR] Headless asset import pass failed!
    popd
    popd
    exit /b %errorlevel%
)

echo [4/5] Compiling C# Solution (ExportRelease)...
dotnet build ..\Runtime.sln -c ExportRelease
if %errorlevel% neq 0 (
    echo [ERROR] dotnet build ExportRelease failed!
    popd
    popd
    exit /b %errorlevel%
)

echo [5/5] Exporting Windows Desktop Binary (if export_presets.cfg exists)...
if exist "export_presets.cfg" (
    if not exist "..\..\bin\CI_Build" mkdir "..\..\bin\CI_Build"
    for /f "usebackq delims=" %%G in (`fgvm which`) do set "GODOT_EXE=%%G"
    set "GODOT_CLI=!GODOT_EXE:.exe=_console.exe!"
    if not exist "!GODOT_CLI!" set "GODOT_CLI=!GODOT_EXE!"
    "!GODOT_CLI!" --headless --export-release "Windows Desktop" "../../bin/CI_Build/BodyFPS.exe"
    if !errorlevel! neq 0 (
        echo [ERROR] Godot export failed!
        popd
        popd
        exit /b !errorlevel!
    )
    echo [SUCCESS] Exported: bin\CI_Build\BodyFPS.exe
) else (
    echo [INFO] Skipping export: export_presets.cfg not yet configured.
)

popd
popd

echo ===================================================
echo [SUCCESS] Build pipeline completed cleanly.
echo ===================================================
exit /b 0
