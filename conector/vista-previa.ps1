# Laboratorio de diseno: compila y guarda una imagen de cada estado de la ventana, sin instalar nada.
param([string]$Salida = "$PSScriptRoot\..\dist\vista")
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\compilar.ps1"
New-Item -ItemType Directory -Force $Salida | Out-Null
$Salida = (Resolve-Path $Salida).Path
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$tipo = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$PSScriptRoot\..\Instalador\KarenVisionSupport.exe")).GetType('Instalador')

$vistas = 'inicio', 'listo', 'error', 'centro'
$fotos = foreach ($v in $vistas) {
    $f = $tipo::new()
    $f.Show()
    $f.Simular($v)
    [Windows.Forms.Application]::DoEvents()
    $todo = New-Object Drawing.Bitmap $f.Width, $f.Height
    $f.DrawToBitmap($todo, (New-Object Drawing.Rectangle 0, 0, $f.Width, $f.Height))
    $f.Hide()
    $todo
}
# Las cuatro juntas en una sola imagen.
$hoja = New-Object Drawing.Bitmap (($fotos[0].Width + 16) * 4), ($fotos[0].Height + 16)
$g = [Drawing.Graphics]::FromImage($hoja)
$g.Clear([Drawing.Color]::FromArgb(200, 204, 214))
for ($i = 0; $i -lt 4; $i++) {
    $fotos[$i].Save("$Salida\$($vistas[$i]).png")
    $g.DrawImage($fotos[$i], ($i * ($fotos[0].Width + 16) + 8), 8)
}
$g.Dispose()
$hoja.Save("$Salida\todas.png")
Write-Host "Imagenes en $Salida"
