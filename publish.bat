@chcp 1251 >nul
@echo off
setlocal
cd /d "%~dp0"

echo ============================================================
echo  Публикация ComplectGroup (Release, win-x64, self-contained)
echo ============================================================
echo.

rem Проверяем, что dotnet доступен
where dotnet >nul 2>&1
if errorlevel 1 (
    echo [ОШИБКА] dotnet не найден в PATH. Установите .NET 8 SDK.
    pause
    exit /b 1
)

rem Останавливаем запущенное приложение (может блокировать файлы)
echo [1/5] Останавливаю запущенное приложение (если работает)...
taskkill /IM ComplectGroup.Web.exe /F >nul 2>&1

rem Удаляем старую папку публикации
echo [2/5] Удаляю старую папку publish...
if exist publish rmdir /s /q publish

rem Полная публикация: Release + win-x64 + рантайм в комплекте
echo [3/5] Публикую проект (это займёт 1-2 минуты)...
dotnet publish ComplectGroup.Web\ComplectGroup.Web.csproj -c Release -r win-x64 --self-contained true -o publish
if errorlevel 1 (
    echo.
    echo [ОШИБКА] Публикация не удалась. См. сообщения выше.
    pause
    exit /b 1
)

rem Копируем базу данных в публикацию (db + wal + shm, чтобы не потерять данные)
echo [4/5] Копирую базу данных...
copy /y "ComplectGroup.Web\ComplectGroup.db" "publish\ComplectGroup.db" >nul
if exist "ComplectGroup.Web\ComplectGroup.db-wal" copy /y "ComplectGroup.Web\ComplectGroup.db-wal" "publish\ComplectGroup.db-wal" >nul
if exist "ComplectGroup.Web\ComplectGroup.db-shm" copy /y "ComplectGroup.Web\ComplectGroup.db-shm" "publish\ComplectGroup.db-shm" >nul

echo [5/5] Готово!
echo.
echo ============================================================
echo  Публикация в папке: %~dp0publish
echo  Копируйте на сервер СОДЕРЖИМОЕ этой папки.
echo  База данных (ComplectGroup.db) уже внутри.
echo ============================================================
pause
