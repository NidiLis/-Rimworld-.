@echo off
setlocal
chcp 65001 >nul
set "DOTNET_CLI_UI_LANGUAGE=en-US"
cd /d "%~dp0"
set "LOG=%CD%\Build.log"
>"%LOG%" echo CinderForge local build 0.2.22-alpha
where dotnet >>"%LOG%" 2>&1
if errorlevel 1 goto nosdk
dotnet --list-sdks >>"%LOG%" 2>&1
set "GAME=%~1"
if not defined GAME if exist "%CD%\GamePath.txt" set /p GAME=<"%CD%\GamePath.txt"
if not defined GAME set /p "GAME=Enter RimWorld installation folder (without quotes): "
set "GAME=%GAME:"=%"
if not defined GAME goto badpath
set "REF=%GAME%"
if not exist "%REF%\Assembly-CSharp.dll" set "REF=%GAME%\RimWorldWin64_Data\Managed"
if not exist "%REF%\Assembly-CSharp.dll" set "REF=%GAME%\RimWorldWin_Data\Managed"
if not exist "%REF%\Assembly-CSharp.dll" goto badpath
>"GamePath.txt" echo %GAME%
>>"%LOG%" echo References: %REF%
set "STAGE=%TEMP%\CinderForge-build-%RANDOM%-%RANDOM%"
mkdir "%STAGE%" || goto failed
echo Building... See Build.log for details.
dotnet build --no-incremental "Source\CinderForge.csproj" -c Release -o "%STAGE%" "-p:GameDir=%REF%" >>"%LOG%" 2>&1
if errorlevel 1 goto failed
if not exist "%STAGE%\CinderForge.dll" goto failed
if not exist "Assemblies" mkdir "Assemblies"
if exist "Assemblies\CinderForge.dll" copy /y "Assemblies\CinderForge.dll" "CinderForge.dll.previous" >nul || goto failed
copy /y "%STAGE%\CinderForge.dll" "Assemblies\CinderForge.dll" >nul || goto failed
>>"%LOG%" echo Installed DLL: %CD%\Assemblies\CinderForge.dll
certutil -hashfile "Assemblies\CinderForge.dll" SHA256 >>"%LOG%" 2>&1
rmdir /s /q "%STAGE%"
echo SUCCESS. Close this window and launch RimWorld.
>>"%LOG%" echo SUCCESS
pause
exit /b 0
:nosdk
echo Install .NET 10 SDK first.
goto failed
:badpath
echo Assembly-CSharp.dll not found. Check the game folder.
if exist "GamePath.txt" del "GamePath.txt"
goto failed
:failed
>>"%LOG%" echo BUILD FAILED
echo Build failed. Send Build.log to ChatGPT.
pause
exit /b 1
