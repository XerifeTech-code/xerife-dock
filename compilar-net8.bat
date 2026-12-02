@echo off
chcp 65001 >nul
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo O SDK do .NET 8 nao esta instalado.
  echo Instale com:  winget install Microsoft.DotNet.SDK.8
  exit /b 1
)
echo Compilando Xerife Dock (.NET 8, arquivo unico, ja inclui o .NET)...
dotnet publish XerifeDock.csproj -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true ^
  -p:PublishReadyToRun=true -o bin-net8
if errorlevel 1 (
  echo *** Erro ao compilar ***
  exit /b 1
)
echo Pronto: bin-net8\XerifeDock.exe
