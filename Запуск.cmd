@echo off
cd /d "%~dp0client"
call npm.cmd install
if errorlevel 1 exit /b 1
call npm.cmd run build
if errorlevel 1 exit /b 1
cd /d "%~dp0server"
dotnet run --no-launch-profile --urls http://localhost:5260
