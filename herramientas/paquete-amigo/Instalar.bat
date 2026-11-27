@echo off
chcp 65001 >nul
setlocal
title Instalar el cooperativo de Darkest Dungeon
echo.
echo  INSTALAR EL COOPERATIVO DE DARKEST DUNGEON
echo  ==========================================
echo  Esto va a:
echo    1. Comprobar que tienes el programa gratuito de Microsoft que necesita la App (.NET 9 Desktop Runtime).
echo    2. Buscar tu Darkest Dungeon en Steam. Solo lo mira: no cambia nada del juego ni de tu partida de siempre.
echo    3. Preparar una copia de trabajo del juego y un perfil cooperativo en la carpeta «DDCoop-Darkest» de tu usuario.
echo    4. Dejar en tu escritorio el acceso «Cooperativo Darkest Dungeon» para abrir la App.
echo  No desactiva el antivirus, no cambia nada de Windows y no borra nada.
echo.
set "APP=%~dp0app"
if not exist "%APP%\DDCoop.Instalador.exe" goto :sin_paquete

rem El programa de Microsoft que necesita la App: «Microsoft.WindowsDesktop.App 9.x».
set "HAY="
dotnet --list-runtimes 2>nul | findstr /c:"Microsoft.WindowsDesktop.App 9." >nul && set "HAY=si"
if not defined HAY if exist "%ProgramFiles%\dotnet\shared\Microsoft.WindowsDesktop.App\" dir /b /ad "%ProgramFiles%\dotnet\shared\Microsoft.WindowsDesktop.App\9.*" >nul 2>&1 && set "HAY=si"
if not defined HAY goto :sin_runtime

"%APP%\DDCoop.Instalador.exe" instalar --paquete "%~dp0." %*
if errorlevel 1 goto :mal
echo.
echo  Todo listo. Ya puedes cerrar esta ventana.
goto :fin

:sin_paquete
echo  ✗ Falta la carpeta «app» del cooperativo junto a este Instalar.bat.
echo    Vuelve a descomprimir el .zip entero en una carpeta nueva y haz doble clic en el Instalar.bat de esa carpeta.
goto :mal

:sin_runtime
echo  ✗ Falta un programa gratuito de Microsoft que la App necesita: el «.NET Desktop Runtime 9» para Windows x64.
echo    Descárgalo de la página oficial de Microsoft:
echo        https://dotnet.microsoft.com/es-es/download/dotnet/9.0
echo    En esa página, en la columna «.NET Desktop Runtime», elige Windows «x64» (el instalador), ábrelo y sigue los pasos.
echo    Después vuelve a hacer doble clic en este Instalar.bat.
goto :mal

:mal
echo.
echo  No se ha podido terminar: lee lo de arriba, que dice qué falta y cómo arreglarlo.
echo  Si no sabes qué hacer, haz una foto de esta ventana y mándasela a Steven.
if not "%DDCOOP_SIN_PAUSA%"=="1" pause
exit /b 1

:fin
if not "%DDCOOP_SIN_PAUSA%"=="1" pause
exit /b 0
