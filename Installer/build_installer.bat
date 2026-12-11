@echo off
rem Builds the Focus Craft Windows installer from Builds\Windows (run "Focus Craft > Build Windows" in Unity first).
set ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe
if not exist "%ISCC%" set ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe
"%ISCC%" "%~dp0FocusCraft.iss"
