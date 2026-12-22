@echo off
setlocal
cd /d "%~dp0"
title Staatsblad Extractor - exe maken

echo.
echo  Staatsblad Extractor: de exe wordt gemaakt.
echo  De eerste keer is internet nodig en kan dit enkele minuten duren.
echo.

where dotnet >nul 2>nul
if errorlevel 1 goto geensdk

set SDK=
for /f "tokens=1 delims=." %%v in ('dotnet --version 2^>nul') do set SDK=%%v
if not defined SDK goto geensdk
if %SDK% LSS 8 goto geensdk

echo  .NET SDK %SDK% gevonden.
echo.

dotnet publish StaatsbladExtractor.csproj -c Release -r win-x64 --self-contained true -p:DotNetVersie=%SDK% -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "%~dp0exe"
if errorlevel 1 goto fout

echo.
echo  Klaar. Het programma staat hier:
echo  %~dp0exe\StaatsbladExtractor.exe
echo.
if not defined GEENPAUZE explorer "%~dp0exe"
if not defined GEENPAUZE pause
exit /b 0

:geensdk
echo  De .NET SDK (versie 8 of nieuwer) is niet gevonden.
echo.
echo  Installeer versie 10 op een van deze manieren en start daarna make_exe.BAT opnieuw:
echo    1. Open de Opdrachtprompt en typ:  winget install Microsoft.DotNet.SDK.10
echo    2. Of download "SDK x64" op:       https://dotnet.microsoft.com/download
echo.
if not defined GEENPAUZE pause
exit /b 1

:fout
echo.
echo  Het maken van de exe is mislukt. Lees de foutmelding hierboven.
echo  Staat het programma nog open? Sluit het dan en probeer opnieuw.
echo.
if not defined GEENPAUZE pause
exit /b 1
