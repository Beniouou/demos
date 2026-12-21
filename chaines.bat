@echo off
chcp 65001 >nul
rem Ouvre la carte des chaines (jeu et plan) en editeur, dans le navigateur : http://localhost:5178/
rem Le plan s enregistre dans tools\Demos.Equilibrage\Chaines\plan-chaines.json ; un element valide peut passer au jeu.
rem Fermer cette fenetre arrete l editeur. Carte seule, sans edition : dotnet run --project tools\Demos.Equilibrage -- chaines
rem L editeur tourne depuis une copie de l outil (dossier temporaire) : il ne bloque pas les autres commandes
rem (simuler.bat, tests, compilation) pendant qu il est ouvert.

cd /d "%~dp0"

rem Deja ouvert : on montre seulement la page.
curl -s -o nul -m 2 http://localhost:5178/ && (
    echo La carte des chaines est deja ouverte : http://localhost:5178/
    start "" http://localhost:5178/
    exit /b 0
)

dotnet build tools\Demos.Equilibrage -nologo -v q
if errorlevel 1 (
    echo La compilation de l outil a echoue.
    pause
    exit /b 1
)

set "COPIE=%TEMP%\demos-carte-chaines"
robocopy "tools\Demos.Equilibrage\bin\Debug\net10.0" "%COPIE%" /MIR /NJH /NJS /NFL /NDL /NP >nul
if errorlevel 8 (
    echo La copie de l outil a echoue.
    pause
    exit /b 1
)

"%COPIE%\Demos.Equilibrage.exe" chaines editer
if errorlevel 1 pause
