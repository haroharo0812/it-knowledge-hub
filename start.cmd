@echo off
rem IT Knowledge Hub をローカルで起動する
setlocal
cd /d "%~dp0"

echo [1/3] 専用 SQL Server インスタンス (localdb)\ItHub を確認します...
sqllocaldb info ItHub >nul 2>&1
if errorlevel 1 (
    echo     インスタンスが無いため新規作成します。
    sqllocaldb create ItHub -s
) else (
    sqllocaldb start ItHub >nul
    echo     起動済みです。
)

echo [2/3] アプリをビルドします...
dotnet build src\ItHub.Web\ItHub.Web.csproj -v q --nologo
if errorlevel 1 (
    echo ビルドに失敗しました。
    pause
    exit /b 1
)

echo [3/3] http://localhost:5285 で起動します。停止は Ctrl+C です。
start "" http://localhost:5285
dotnet run --project src\ItHub.Web\ItHub.Web.csproj --urls http://localhost:5285

endlocal
