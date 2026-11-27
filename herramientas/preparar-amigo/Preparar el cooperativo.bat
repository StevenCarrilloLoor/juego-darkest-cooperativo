@echo off
rem Prepara este PC para el cooperativo de Darkest Dungeon con Steven. Antes de hacer nada dice lo que va a hacer
rem y te deja cerrar la ventana. No borra nada ni toca tus juegos, tus partidas, OneDrive ni el antivirus.
chcp 65001 >nul
title Preparar el cooperativo de Darkest Dungeon
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0preparar.ps1" %*
