@echo off
rem データベースを作り直して初期データを入れ直す
setlocal
cd /d "%~dp0"

echo データベース ItHubDb を削除して作り直します。
echo 登録済みの依頼チケットと記事はすべて消えます。
choice /c YN /m "続行しますか"
if errorlevel 2 goto :eof

sqllocaldb start ItHub >nul 2>&1
dotnet ef database drop -f --project src\ItHub.Web\ItHub.Web.csproj
echo 次回の start.cmd 起動時に、スキーマ作成と初期データ投入が自動で行われます。
pause
endlocal
