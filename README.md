<div align="center">

# KarenVision Support

**Soporte remoto para equipos Windows, con un agente de IA por equipo.**

Módulo de soporte de **[KarenVision](https://karenvision.com)**, la plataforma de videovigilancia que resguarda, analiza y supervisa tus cámaras con inteligencia.

**[Sitio oficial: karenvision.com](https://karenvision.com)**

![Panel de soporte](docs/img/panel.png)

</div>

## Qué es

KarenVision Support conecta al equipo de soporte con las máquinas de sus clientes, estén donde estén, a través del túnel TCP de [RustDesk](https://rustdesk.com). No hace falta abrir puertos ni estar en la misma red.

- **Panel web** con equipos, departamentos, historial y chat (texto, adjuntos, notas de voz y dictado).
- **Un agente de IA por equipo** (Claude Sonnet, Opus o Haiku) que ayuda a diagnosticar usando la bitácora de ese equipo.
- **PowerShell remoto** desde el panel, la consola o Claude Code.
- **Bitácora por equipo** en Markdown, compatible con Obsidian.
- **Equipos críticos** protegidos con un PIN de 4 dígitos.
- **Un solo instalador gráfico** para el equipo del cliente o para el centro de soporte.

## Instalador

| Antes de conectar | Equipo conectado | Centro de soporte |
|---|---|---|
| ![Inicio](docs/img/inicio.png) | ![Listo](docs/img/listo.png) | ![Centro](docs/img/centro.png) |

*Las capturas usan datos de ejemplo.*

## Cómo funciona

```mermaid
flowchart LR
    A[Panel o Claude Code] --> B[Túnel TCP de RustDesk]
    B --> C[Conector en el equipo<br/>127.0.0.1:8771]
    C --> D[PowerShell]
```

El conector solo escucha en el propio equipo (`127.0.0.1`) y cada orden y respuesta van firmadas con HMAC-SHA256. El panel solo es accesible desde el PC donde corre (`127.0.0.1:8770`).

## Inicio rápido

**Requisitos:** Windows 10 o posterior, [Node.js](https://nodejs.org) y [RustDesk](https://rustdesk.com). Para los agentes, [Claude Code](https://claude.com/claude-code).

```powershell
# 1. Compilar el instalador
powershell -ExecutionPolicy Bypass -File conector\compilar.ps1

# 2. Arrancar el panel y abrir http://127.0.0.1:8770
cd panel; node servidor.js
```

3. Ejecuta `Instalador\KarenVisionSupport.exe` en el equipo a atender.
4. Copia el código que muestra y pégalo en el panel, en **+ Agregar equipo**.

## Desde la consola

```powershell
.\panel\soporte.ps1 equipos
.\panel\soporte.ps1 ejecutar <ID> "Get-PSDrive C"
.\panel\soporte.ps1 nota <ID> "Qué se encontró y qué se hizo"
```

La guía completa para personas y agentes está en [SKILL.md](.claude/skills/soporte-remoto/SKILL.md).

## Estructura

| Carpeta | Contenido |
|---|---|
| `conector/` | Instalador gráfico (C#) y conector (PowerShell) |
| `panel/` | Panel web (Node.js, sin dependencias) y consola |
| `.claude/skills/` | Skill para operar y reconstruir el proyecto con un agente |
| `skill/` | Skill empaquetado con el código |

## Licencia

[MIT](LICENSE). RustDesk es un proyecto independiente con [licencia propia](https://github.com/rustdesk/rustdesk/blob/master/LICENCE) (AGPL-3.0).

## Seguridad y uso responsable

> [!WARNING]
> Esta herramienta da **control total (SYSTEM)** de los equipos donde se instala. Úsala solo en equipos propios o con autorización, e informa a quien los usa.

- Cerrar la ventana de conexión de RustDesk **no** revoca el acceso: hay que desinstalar el conector.
- El panel no pide contraseña; úsalo en un PC de confianza.
- No subas `panel/data/` ni `bitacora/`: contienen claves e información de equipos.
- El servidor público de RustDesk es para uso personal o interno. Para ofrecerlo como servicio, usa un servidor propio.

---

<div align="center">

**[KarenVision](https://karenvision.com)** · Videovigilancia inteligente en tu propia infraestructura

</div>
