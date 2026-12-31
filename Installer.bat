@echo off
setlocal
set "HERE=%~dp0"
set "DEST=%LOCALAPPDATA%\Folderize"
if not exist "%DEST%\fonts" mkdir "%DEST%\fonts"
copy /y "%HERE%Folderize.exe" "%DEST%\" >nul
copy /y "%HERE%Folderize.dll" "%DEST%\" >nul
copy /y "%HERE%icon.ico" "%DEST%\" >nul
copy /y "%HERE%icon.png" "%DEST%\" >nul
copy /y "%HERE%fonts\*" "%DEST%\fonts\" >nul
start "" "%DEST%\Folderize.exe" --install --dll "%DEST%\Folderize.dll"
