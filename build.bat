@echo off
setlocal
if "%KSP_ROOT%"=="" (echo Set KSP_ROOT to your KSP installation directory.& exit /b 1)
dotnet build "%~dp0VesselPOV.csproj" -c Release -p:KspManagedDir="%KSP_ROOT%\KSP_x64_Data\Managed"
endlocal