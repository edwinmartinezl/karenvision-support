# KarenVision Support

Panel web y consola para dar soporte a equipos Windows en cualquier lugar, usando el túnel TCP de [RustDesk](https://rustdesk.com).

## Inicio rápido

1. Instala Node.js y RustDesk en tu PC.
2. `powershell -ExecutionPolicy Bypass -File conector\compilar.ps1`
3. `cd panel; node servidor.js` y abre `http://127.0.0.1:8770`.
4. Ejecuta `Instalador\KarenVisionSupport.exe` en el equipo a atender y pega su código en **+ Agregar equipo**.

Las instrucciones completas están en `.claude/skills/soporte-remoto/SKILL.md`.

## Aviso

Esta herramienta da control total (SYSTEM) de los equipos donde se instala. Úsala solo en equipos propios o con autorización, e informa a quien los usa.
