@echo off
rem 専用 SQL Server インスタンスを停止する(PC の常駐を減らしたいとき)
setlocal
sqllocaldb stop ItHub
sqllocaldb info ItHub
pause
endlocal
