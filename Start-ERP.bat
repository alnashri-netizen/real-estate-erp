@echo off
cd /d "%~dp0"
echo Starting Real Estate ERP V3.0 Server on http://127.0.0.1:5080/ ...
start "" http://127.0.0.1:5080/
RealEstateERP.exe --port 5080
pause
