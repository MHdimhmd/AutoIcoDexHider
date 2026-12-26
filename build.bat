@echo off
cd /d "%~dp0"
taskkill /f /im EyeRest.exe >nul 2>&1
timeout /t 1 >nul
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /win32icon:eye.ico /win32manifest:app.manifest /out:EyeRest.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll EyeRest.cs
if errorlevel 1 (pause) else (start "" EyeRest.exe)
