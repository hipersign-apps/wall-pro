@echo off
rem 28 Dec 2026: Wall Pro camera load test (see README.md). Run on a second PC, not on the V-Server.
rem   LoadTest.cmd 192.168.1.50                 200 low-resolution cameras for 3 minutes
rem   LoadTest.cmd 192.168.1.50 --case fhd:32   any other options of camera-load-test.py
setlocal
cd /d "%~dp0"
where python >nul 2>nul || (echo Python 3 is needed: https://www.python.org/downloads/ & pause & exit /b 1)
if not exist mediamtx.exe set DL=--download
if not exist ffmpeg.exe where ffmpeg >nul 2>nul || set DL=--download
set SRV=%1
if "%SRV%"=="" set /p SRV=V-Server address (for example 192.168.1.50): 
shift
python camera-load-test.py --server https://%SRV%:8443 %DL% %1 %2 %3 %4 %5 %6 %7 %8 %9
pause
