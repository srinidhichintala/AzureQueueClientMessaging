@echo off
echo Starting Message Sender
echo =======================
echo.
echo Make sure the receiver is running first (use start-receiver.bat)
echo.
echo Press any key to start the sender, or Ctrl+C to cancel...
pause > nul

cd sender
echo Starting sender application...
dotnet run
