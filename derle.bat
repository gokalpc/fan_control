@echo off
rem Fan Kontrol build script - uses the .NET Framework 4 compiler that ships with Windows. No SDK needed.
rem Fan Kontrol derleme betigi - Windows ile gelen .NET Framework 4 derleyicisini kullanir, ek kurulum gerekmez.
cd /d "%~dp0"
if not exist bin mkdir bin
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ ^
  /out:bin\FanKontrol.exe /win32manifest:src\app.manifest /win32icon:src\fan.ico ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll ^
  src\Donanim.cs src\Kontroller.cs src\AnaForm.cs
if errorlevel 1 (
  echo DERLEME HATASI / BUILD FAILED
  if not defined CI pause
  exit /b 1
)
echo Derlendi / Built: bin\FanKontrol.exe
