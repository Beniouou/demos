@echo off
chcp 65001 >nul
rem Ouvre la carte des chaines (jeu et plan) en editeur, dans le navigateur : http://localhost:5178/
rem Le plan s enregistre dans tools\Demos.Equilibrage\Chaines\plan-chaines.json ; un element valide peut passer au jeu.
rem Fermer cette fenetre arrete l editeur. Carte seule, sans edition : dotnet run --project tools\Demos.Equilibrage -- chaines

cd /d "%~dp0"

dotnet build tools\Demos.Equilibrage -nologo -v q
if errorlevel 1 (
    echo La compilation de l outil a echoue.
    pause
    exit /b 1
)

dotnet run --no-build --project tools\Demos.Equilibrage -- chaines editer
if errorlevel 1 pause
