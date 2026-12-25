@echo off
setlocal EnableExtensions

cd /d "%~dp0"
set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
if not exist "%ROOT%\FOCalcNext" if exist "%ROOT%\..\..\FOCalcNext" for %%I in ("%ROOT%\..\..") do set "ROOT=%%~fI"

set "CALC_CORE_DIR=%ROOT%\FOCalcNext\src\FOCalcNext.Core"
set "CALC_APP_DIR=%ROOT%\FOCalcNext\src\FOCalcNext.App"
set "CALC_PROJ=%CALC_APP_DIR%\FOCalcNext.App.csproj"
set "CATALOG_CS=%CALC_CORE_DIR%\Catalog\GameCatalog.cs"
set "LAUNCHER_DIR=%ROOT%\FOLauncher"
set "DIST_CALC=%ROOT%\dist_calc"
set "DIST_DIR=%ROOT%\dist"
set "TEMP_CALC_EXE=%TEMP%\FOLauncher_FOCalcNext\FOCalcNext.exe"

echo ============================================================
echo   AWTD Build: FOCalcNext (.NET 8) + FOLauncher (Embedded)
echo ============================================================
echo.

if not exist "%CALC_PROJ%" goto :err_no_calc_proj
if not exist "%LAUNCHER_DIR%\PipBoy.cs" goto :err_no_launcher

findstr /c:"rq_hp" "%CATALOG_CS%" >nul 2>&1
if errorlevel 1 goto :err_old_patch

where dotnet >nul 2>&1
if errorlevel 1 goto :err_no_dotnet

set "CSC="
if exist "%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not defined CSC if exist "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not defined CSC goto :err_no_csc

echo [1/4] Cleaning previous build output, bin/obj caches, and temp cache...
if exist "%DIST_CALC%" rmdir /s /q "%DIST_CALC%"
if exist "%DIST_DIR%" rmdir /s /q "%DIST_DIR%"
if exist "%LAUNCHER_DIR%\FOCalcNext.exe" del /f /q "%LAUNCHER_DIR%\FOCalcNext.exe"
if exist "%CALC_CORE_DIR%\bin" rmdir /s /q "%CALC_CORE_DIR%\bin"
if exist "%CALC_CORE_DIR%\obj" rmdir /s /q "%CALC_CORE_DIR%\obj"
if exist "%CALC_APP_DIR%\bin" rmdir /s /q "%CALC_APP_DIR%\bin"
if exist "%CALC_APP_DIR%\obj" rmdir /s /q "%CALC_APP_DIR%\obj"
if exist "%TEMP_CALC_EXE%" del /f /q "%TEMP_CALC_EXE%" >nul 2>&1
if exist "%TEMP_CALC_EXE%" echo [WARN] Close running FOCalcNext.exe or launcher may keep old temp copy: "%TEMP_CALC_EXE%"
mkdir "%DIST_CALC%"
mkdir "%DIST_DIR%"

echo [2/4] Publishing FOCalcNext (clean single-file, framework-dependent, win-x64)...
dotnet publish "%CALC_PROJ%" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=embedded -o "%DIST_CALC%"
if errorlevel 1 goto :err_calc_build
if not exist "%DIST_CALC%\FOCalcNext.exe" goto :err_calc_missing

copy /y "%DIST_CALC%\FOCalcNext.exe" "%LAUNCHER_DIR%\FOCalcNext.exe" >nul
if errorlevel 1 goto :err_copy_calc

echo [3/4] Compiling FOLauncher with embedded FOCalcNext.exe...
pushd "%LAUNCHER_DIR%"

set "ICON_ARG="
if exist "abomb.ico" set "ICON_ARG=/win32icon:abomb.ico"

set "BG_ARG="
if exist "bg.jpg" set "BG_ARG=/resource:bg.jpg,bg.jpg"

"%CSC%" /nologo /target:winexe /out:"%DIST_DIR%\FOLauncher.exe" %ICON_ARG% %BG_ARG% /resource:FOCalcNext.exe,FOCalcNext.exe /r:System.dll,System.Core.dll,System.Xml.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Data.dll PipBoy.cs
set "CSC_ERR=%errorlevel%"
popd
if not "%CSC_ERR%"=="0" goto :err_launcher_build
if not exist "%DIST_DIR%\FOLauncher.exe" goto :err_launcher_missing

echo [4/4] Copying runtime files (strings.xml, mod folders, and SDK quests viewer) to dist...
if exist "%LAUNCHER_DIR%\strings.xml" copy /y "%LAUNCHER_DIR%\strings.xml" "%DIST_DIR%\strings.xml" >nul
for %%D in (FI KK LS PE RD WL) do (
    if exist "%LAUNCHER_DIR%\%%D" xcopy "%LAUNCHER_DIR%\%%D" "%DIST_DIR%\%%D\" /E /I /Y /Q >nul
)

set "TLA_PROJ=%ROOT%\TLAQuests\FOnlineQuestViewer\FOnlineQuestViewer.csproj"
if exist "%TLA_PROJ%" (
    echo [4b] Publishing standalone FOnlineTLAQuestViewer.exe into LS...
    if exist "%ROOT%\TLAQuests\FOnlineQuestViewer\bin" rmdir /s /q "%ROOT%\TLAQuests\FOnlineQuestViewer\bin"
    if exist "%ROOT%\TLAQuests\FOnlineQuestViewer\obj" rmdir /s /q "%ROOT%\TLAQuests\FOnlineQuestViewer\obj"
    dotnet publish "%TLA_PROJ%" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=embedded -o "%DIST_DIR%\LS"
    if errorlevel 1 echo [WARN] Failed to republish FOnlineTLAQuestViewer.exe; keeping existing copy in LS if present.
    if exist "%DIST_DIR%\LS\FOnlineTLAQuestViewer.exe" copy /y "%DIST_DIR%\LS\FOnlineTLAQuestViewer.exe" "%LAUNCHER_DIR%\LS\FOnlineTLAQuestViewer.exe" >nul
)

echo.
echo ============================================================
echo   BUILD SUCCEEDED (FOCalcNext 2.5 + FOLauncher + SDK Quests)
echo ============================================================
dir "%DIST_CALC%\FOCalcNext.exe" "%DIST_DIR%\FOLauncher.exe" | findstr /i ".exe"
if exist "%DIST_DIR%\LS\FOnlineTLAQuestViewer.exe" dir "%DIST_DIR%\LS\FOnlineTLAQuestViewer.exe" | findstr /i ".exe"
echo.
echo   Launcher (with embedded calculator): %DIST_DIR%\FOLauncher.exe
echo   Standalone calculator:               %DIST_CALC%\FOCalcNext.exe
echo   SDK quests viewer:                   %DIST_DIR%\LS\FOnlineTLAQuestViewer.exe
echo.
if /i not "%~1"=="--nopause" pause
exit /b 0

:err_no_calc_proj
echo [ERROR] Calculator project not found: "%CALC_PROJ%"
goto :fail

:err_no_launcher
echo [ERROR] Launcher source not found: "%LAUNCHER_DIR%\PipBoy.cs"
goto :fail

:err_old_patch
echo [ERROR] Old GameCatalog.cs detected (rq_hp not found).
echo Extract the patch archive directly into "%ROOT%" with overwrite enabled!
goto :fail

:err_no_dotnet
echo [ERROR] .NET SDK (dotnet) not found in PATH. Install .NET 8 SDK.
goto :fail

:err_no_csc
echo [ERROR] .NET Framework 4.0 C# compiler (csc.exe) not found.
goto :fail

:err_calc_build
echo [ERROR] Failed to publish FOCalcNext.
goto :fail

:err_calc_missing
echo [ERROR] Expected output not found: "%DIST_CALC%\FOCalcNext.exe"
goto :fail

:err_copy_calc
echo [ERROR] Failed to copy FOCalcNext.exe into FOLauncher folder.
goto :fail

:err_launcher_build
echo [ERROR] Failed to compile FOLauncher.exe.
goto :fail

:err_launcher_missing
echo [ERROR] Expected output not found: "%DIST_DIR%\FOLauncher.exe"
goto :fail

:fail
echo.
echo Build aborted.
if /i not "%~1"=="--nopause" pause
exit /b 1
