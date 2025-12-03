@echo off
echo Starting Azure Messaging Test Setup
echo ====================================
echo.
echo This will start the receiver service.
echo Make sure you've updated the connection string in receiver/appsettings.json
echo.
echo Press any key to start the receiver, or Ctrl+C to cancel...
pause > nul

cd receiver
echo Starting receiver service...
dotnet run
