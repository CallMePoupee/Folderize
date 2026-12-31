@echo off
setlocal EnableExtensions EnableDelayedExpansion
title Folderize
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Le compilateur .NET Framework est introuvable.
  pause
  exit /b 1
)
set "OUT=%LOCALAPPDATA%\MoveToNamedFolder"
if not exist "%OUT%" mkdir "%OUT%"
set "HERE=%~dp0"
set "REFS=/reference:System.Windows.Forms.dll /reference:System.Drawing.dll"
if not exist "%OUT%\fonts" mkdir "%OUT%\fonts"
copy /y "%HERE%fonts\*.ttf" "%OUT%\fonts\" >nul
copy /y "%HERE%fonts\*.otf" "%OUT%\fonts\" >nul
copy /y "%HERE%fonts\FontAwesome-LICENSE.txt" "%OUT%\fonts\" >nul
copy /y "%HERE%icon.ico" "%OUT%\icon.ico" >nul
if errorlevel 1 goto :fail
copy /y "%HERE%icon.png" "%OUT%\icon.png" >nul
if errorlevel 1 goto :fail

set "DLL=%OUT%\MoveToNamedFolder.dll"
"%CSC%" /nologo /target:library /platform:x64 /optimize+ /utf8output /win32icon:"%OUT%\icon.ico" %REFS% /out:"%DLL%" "%HERE%Strings.cs" "%HERE%MoveToNamedFolder.cs" >"%OUT%\csc-dll.log" 2>&1
if errorlevel 1 (
  ren "%DLL%" "MoveToNamedFolder-locked.dll" >nul 2>&1
  "%CSC%" /nologo /target:library /platform:x64 /optimize+ /utf8output /win32icon:"%OUT%\icon.ico" %REFS% /out:"%DLL%" "%HERE%Strings.cs" "%HERE%MoveToNamedFolder.cs" >"%OUT%\csc-dll.log" 2>&1
)
if errorlevel 1 (
  set "DLL=%OUT%\MoveToNamedFolder-%RANDOM%.dll"
  "%CSC%" /nologo /target:library /platform:x64 /optimize+ /utf8output /win32icon:"%OUT%\icon.ico" %REFS% /out:"!DLL!" "%HERE%Strings.cs" "%HERE%MoveToNamedFolder.cs" >"%OUT%\csc-dll.log" 2>&1
)
if errorlevel 1 (
  type "%OUT%\csc-dll.log"
  goto :fail
)

set "EXE=%OUT%\Folderize.exe"
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /utf8output /win32manifest:"%HERE%app.manifest" /win32icon:"%OUT%\icon.ico" %REFS% /out:"%EXE%" "%HERE%Strings.cs" "%HERE%MoveToNamedFolder.cs" >"%OUT%\csc-exe.log" 2>&1
if errorlevel 1 (
  set "EXE=%OUT%\Folderize-%RANDOM%.exe"
  "%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /utf8output /win32manifest:"%HERE%app.manifest" /win32icon:"%OUT%\icon.ico" %REFS% /out:"!EXE!" "%HERE%Strings.cs" "%HERE%MoveToNamedFolder.cs" >"%OUT%\csc-exe.log" 2>&1
)
if errorlevel 1 (
  type "%OUT%\csc-exe.log"
  goto :fail
)

for %%F in ("%OUT%\MoveToNamedFolder-*.dll") do (
  if /I not "%%~fF"=="!DLL!" del /f /q "%%~fF" >nul 2>&1
)
for %%F in ("%OUT%\MoveToNamedFolder-*.exe") do (
  if /I not "%%~fF"=="!EXE!" del /f /q "%%~fF" >nul 2>&1
)
for %%F in ("%OUT%\Folderize-*.exe") do (
  if /I not "%%~fF"=="!EXE!" del /f /q "%%~fF" >nul 2>&1
)
del /f /q "%OUT%\MoveToNamedFolder.exe" >nul 2>&1

start "" "!EXE!" --install --dll "!DLL!"
exit /b 0
:fail
echo La compilation a echoue.
pause
exit /b 1
