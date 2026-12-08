@echo off
setlocal
set "APPDATA=%~dp0..\.dotnet-appdata"
"%ProgramFiles%\dotnet\dotnet.exe" %*
