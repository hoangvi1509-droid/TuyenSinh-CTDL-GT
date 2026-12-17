@echo off
cd /d "%~dp0"
dotnet --info || exit /b 1
dotnet build TuyenSinh.sln -c Release || exit /b 1
dotnet test TuyenSinh.sln -c Release --no-build || exit /b 1
pause
