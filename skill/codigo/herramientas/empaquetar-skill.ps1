# Genera la carpeta skill\ (instrucciones + codigo), sin datos ni claves, para compartirla.
$ErrorActionPreference = 'Stop'
$raiz = (Resolve-Path "$PSScriptRoot\..").Path
$skill = Join-Path $raiz 'skill'

# Lista explicita: nada de panel\data, bitacora ni ejecutables.
$archivos = 'README.md', '.gitignore',
    'conector\SoporteIT.cs', 'conector\RustDesk.cs', 'conector\Interfaz.cs', 'conector\Servidor.cs', 'conector\guia.html', 'conector\vista-previa.ps1', 'conector\compilar.ps1', 'conector\conector.ps1',
    'panel\servidor.js', 'panel\index.html', 'panel\tunel.js', 'panel\bitacora.js', 'panel\pin.js', 'panel\chat.js',
    'panel\chat-ui.js', 'panel\soporte.ps1', 'herramientas\empaquetar-skill.ps1'

# Carpeta generada: se vacia para no arrastrar archivos viejos.
if (Test-Path "$skill\codigo") { Remove-Item "$skill\codigo" -Recurse -Force }

foreach ($a in $archivos) {
    $destino = Join-Path "$skill\codigo" $a
    New-Item -ItemType Directory -Force (Split-Path $destino) | Out-Null
    Copy-Item (Join-Path $raiz $a) $destino -Force
}
Copy-Item "$raiz\.claude\skills\soporte-remoto\SKILL.md" "$skill\SKILL.md" -Force
Write-Host "Skill empaquetado en $skill ($($archivos.Count) archivos de codigo)"
