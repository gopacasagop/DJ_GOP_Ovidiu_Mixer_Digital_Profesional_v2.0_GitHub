@echo off
echo ============================================================
echo   DJ GOP Ovidiu Mixer Digital Profesional v2.0 - Build
echo ============================================================
echo.
dotnet publish DJGopMixer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
if %errorlevel% neq 0 (
    echo.
    echo [EROARE] Compilarea a esuat. Verifica daca ai instalat .NET 8 SDK.
    pause
    exit /b 1
)
echo.
echo [SUCCES] Fisierul EXE v2.0 a fost generat in folderul: publish\
explorer publish
pause
