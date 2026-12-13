@echo off
chcp 65001 >nul
cd /d "%~dp0"
set FW=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set WPF=%FW%\WPF
set REFS=/r:"%WPF%\PresentationCore.dll" /r:"%WPF%\PresentationFramework.dll" /r:"%WPF%\WindowsBase.dll" /r:"%FW%\System.Xaml.dll" /r:System.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Management.dll /r:System.Data.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll
rem API de midia do Windows 10/11 ("Tocando agora"): metadados que ja vem no proprio Windows
set WINMD=%WINDIR%\System32\WinMetadata
set REFS=%REFS% /r:"%WINMD%\Windows.Media.winmd" /r:"%WINMD%\Windows.Foundation.winmd" /r:"%WINMD%\Windows.Storage.winmd" /r:"%WINMD%\Windows.UI.winmd" /r:"%WINMD%\Windows.ApplicationModel.winmd" /r:"%WINMD%\Windows.Devices.winmd" /r:"%FW%\System.Runtime.dll" /r:"%FW%\System.Runtime.InteropServices.WindowsRuntime.dll"
rem anuncios dos patrocinadores: WebView2 (Edge) vai dentro do .exe
set WV=assets\webview2
set WVRES=/resource:%WV%\Microsoft.Web.WebView2.Core.dll,wv2.Core.dll /resource:%WV%\Microsoft.Web.WebView2.Wpf.dll,wv2.Wpf.dll /resource:%WV%\WebView2Loader-x64.dll,wv2.Loader-x64.dll /resource:%WV%\WebView2Loader-x86.dll,wv2.Loader-x86.dll /resource:%WV%\WebView2Loader-arm64.dll,wv2.Loader-arm64.dll
set NDP=redist\NDP48-x86-x64-AllOS-ENU.exe
set PAPEIS=Papeis de Parede (4K)
if not exist bin mkdir bin

rem AnyCPU: o mesmo .exe roda em Windows 10/11 de 64 e de 32 bits
echo [1/3] Xerife Dock...
set FONTES=
if exist assets\fonts\Inter-Regular.ttf set FONTES=/resource:assets\fonts\Inter-Light.ttf,Inter-Light.ttf /resource:assets\fonts\Inter-Regular.ttf,Inter-Regular.ttf /resource:assets\fonts\Inter-Medium.ttf,Inter-Medium.ttf /resource:assets\fonts\Inter-SemiBold.ttf,Inter-SemiBold.ttf /resource:assets\fonts\Inter-Bold.ttf,Inter-Bold.ttf
"%FW%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /win32icon:assets\icone.ico /resource:assets\icone.png,icone.png %FONTES% %WVRES% /out:bin\XerifeDock.exe %REFS% /r:System.Net.Http.dll /r:System.Drawing.dll /r:%WV%\Microsoft.Web.WebView2.Core.dll /r:%WV%\Microsoft.Web.WebView2.Wpf.dll src\*.cs
if errorlevel 1 goto erro

echo [2/3] Instalador completo (inclui o .NET Framework 4.8 oficial da Microsoft e os papeis de parede)...
if not exist "%PAPEIS%\*.jpg" (
  echo *** Falta a pasta "%PAPEIS%" - gere com: bin\XerifeDock.exe --gerar-papeis "%PAPEIS%" 3840 2160
  goto erro
)
if exist bin\papeis.zip del /q bin\papeis.zip
powershell -NoProfile -Command "Compress-Archive -Path '%PAPEIS%\*.jpg','%PAPEIS%\*.mp4' -DestinationPath 'bin\papeis.zip' -CompressionLevel Optimal"
if not exist %NDP% (
  echo *** Falta %NDP% - baixe o instalador offline do .NET Framework 4.8 em https://go.microsoft.com/fwlink/?linkid=2088631
  goto erro
)
"%FW%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /win32icon:assets\icone.ico /resource:assets\icone.png,icone.png /resource:bin\XerifeDock.exe,XerifeDock.exe /resource:%NDP%,NDP48-x86-x64-AllOS-ENU.exe /resource:bin\papeis.zip,papeis.zip /out:bin\XerifeDock-Instalador.exe %REFS% /r:System.IO.Compression.dll setup\Instalador.cs
if errorlevel 1 goto erro
del /q bin\papeis.zip

echo [3/3] Versao portatil completa...
if exist bin\portatil rmdir /s /q bin\portatil
mkdir bin\portatil\XerifeDock\componentes
copy /y bin\XerifeDock.exe bin\portatil\XerifeDock\ >nul
copy /y LEIA-ME.md bin\portatil\XerifeDock\LEIA-ME.txt >nul
copy /y LICENCA.txt bin\portatil\XerifeDock\ >nul
copy /y %NDP% bin\portatil\XerifeDock\componentes\ >nul
mkdir "bin\portatil\XerifeDock\Papeis de Parede"
copy /y "%PAPEIS%\*.jpg" "bin\portatil\XerifeDock\Papeis de Parede\" >nul
copy /y "%PAPEIS%\*.mp4" "bin\portatil\XerifeDock\Papeis de Parede\" >nul
echo Versao portatil do Xerife Dock: as configuracoes ficam na pasta "dados" ao lado do programa.> bin\portatil\XerifeDock\portatil.txt
(
echo Componentes incluidos
echo.
echo NDP48-x86-x64-AllOS-ENU.exe = instalador oficial do .NET Framework 4.8 da Microsoft.
echo Ja vem no Windows 10 ^(versao 1903 ou mais nova^) e no Windows 11.
echo So e usado em Windows 10 antigos: o Xerife Dock pergunta e instala sozinho se faltar.
) > bin\portatil\XerifeDock\componentes\LEIA-ME.txt
if exist bin\XerifeDock-Portatil.zip del /q bin\XerifeDock-Portatil.zip
powershell -NoProfile -Command "Compress-Archive -Path 'bin\portatil\XerifeDock' -DestinationPath 'bin\XerifeDock-Portatil.zip' -Force"
rmdir /s /q bin\portatil

echo Pronto: bin\XerifeDock.exe, bin\XerifeDock-Instalador.exe e bin\XerifeDock-Portatil.zip
exit /b 0

:erro
echo.
echo *** Erro ao compilar ***
exit /b 1
