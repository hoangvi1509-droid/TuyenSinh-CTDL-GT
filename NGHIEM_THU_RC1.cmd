@echo off
cd /d "%~dp0"
where python >nul 2>&1
if not errorlevel 1 (
  python Tools\acceptance_rc1.py
  goto done
)
where py >nul 2>&1
if not errorlevel 1 (
  py -3 Tools\acceptance_rc1.py
  goto done
)
echo Python 3 is required for the automated HTTP acceptance runner.
echo Use NGHIEM_THU.cmd for Build and MSTest only.
exit /b 1
:done
set "rc=%errorlevel%"
echo Exit code: %rc%. See Results\RC1_*\summary.txt
pause
exit /b %rc%
