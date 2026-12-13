@echo off
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo C# compiler not found.
  pause
  exit /b 1
)
taskkill /im MiniCozy.exe /f >nul 2>&1
"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:MiniCozy.exe /win32icon:minicozy.ico /r:System.Drawing.dll /r:System.Windows.Forms.dll MiniCozy.cs
if errorlevel 1 (
  echo.
  echo BUILD FAILED
  pause
  exit /b 1
)
echo.
echo OK: MiniCozy.exe
pause
