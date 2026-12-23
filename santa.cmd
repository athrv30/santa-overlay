@echo off
rem Run any command through Santa:  santa npm run build
rem He cheers if it succeeds and panics if it fails. The exit code is passed on unchanged.
if "%~1"=="" (echo Usage: santa ^<command^>   e.g.  santa npm run build & exit /b 1)
call %*
set "SANTA_RC=%ERRORLEVEL%"
if "%SANTA_RC%"=="0" (start "" "%~dp0SantaOverlay.exe" --pass) else (start "" "%~dp0SantaOverlay.exe" --fail)
exit /b %SANTA_RC%
