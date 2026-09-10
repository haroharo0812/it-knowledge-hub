@echo off
rem 自動テストをまとめて実行する
setlocal
cd /d "%~dp0"
sqllocaldb start ItHub >nul 2>&1
dotnet test tests\ItHub.Tests\ItHub.Tests.csproj --nologo
pause
endlocal
