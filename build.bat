@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"

set PROJ=src\XXMISkinManager\XXMISkinManager.csproj

where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET 8 SDK not found. Please install it: https://dotnet.microsoft.com/download/dotnet/8.0
  echo 找不到 .NET 8 SDK，請先安裝。
  pause
  exit /b 1
)

if /i "%1"=="folder" goto folder

echo Building single exe... / 建置單一 exe...
if exist dist\single rmdir /s /q dist\single
dotnet publish %PROJ% -c Release -r win-x64 -p:Platform=x64 ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:IncludeAllContentForSelfExtract=true -p:DebugType=none -o dist\single
if errorlevel 1 goto fail
echo.
echo Done / 完成: %~dp0dist\single\XXMISkinManager.exe
pause
exit /b 0

:folder
echo Building folder version... / 建置資料夾版本...
if exist dist\folder rmdir /s /q dist\folder
dotnet publish %PROJ% -c Release -r win-x64 -p:Platform=x64 -p:DebugType=none -o dist\folder
if errorlevel 1 goto fail
echo.
echo Done / 完成: %~dp0dist\folder\XXMISkinManager.exe
pause
exit /b 0

:fail
echo.
echo Build failed. / 建置失敗。
pause
exit /b 1
