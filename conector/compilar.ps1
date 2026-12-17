# Genera KarenVisionSupport.exe con el compilador que ya trae Windows. No necesita instalar nada.
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$manifiesto = "$env:TEMP\soporteit.manifest"
# requireAdministrator: Windows pide permiso al abrir. dpiAware: texto nitido en pantallas escaladas.
@'
<?xml version="1.0" encoding="utf-8"?>
<assembly xmlns="urn:schemas-microsoft-com:asm.v1" manifestVersion="1.0">
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v3"><security><requestedPrivileges>
    <requestedExecutionLevel level="requireAdministrator" uiAccess="false" />
  </requestedPrivileges></security></trustInfo>
  <application xmlns="urn:schemas-microsoft-com:asm.v3"><windowsSettings>
    <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true</dpiAware>
  </windowsSettings></application>
</assembly>
'@ | Set-Content $manifiesto -Encoding UTF8

# Icono: el ojo de KarenVision.
Add-Type -AssemblyName System.Drawing
$bmp = New-Object Drawing.Bitmap 256, 256
$g = [Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(29, 37, 52))), 2, 2, 252, 252)
$lila = [Drawing.Color]::FromArgb(200, 135, 245)
$ojo = New-Object Drawing.Drawing2D.GraphicsPath
$ojo.AddBezier(32, 128, 72, 52, 184, 52, 224, 128)
$ojo.AddBezier(224, 128, 184, 204, 72, 204, 32, 128)
$g.DrawPath((New-Object Drawing.Pen ([Drawing.Color]::FromArgb(238, 241, 247)), 16), $ojo)
$g.DrawEllipse((New-Object Drawing.Pen $lila, 16), 96, 96, 64, 64)
$g.FillEllipse((New-Object Drawing.SolidBrush $lila), 115, 115, 26, 26)
$g.Dispose()
$png = New-Object IO.MemoryStream
$bmp.Save($png, [Drawing.Imaging.ImageFormat]::Png)
$icono = "$env:TEMP\soporteit.ico"
$w = New-Object IO.BinaryWriter ([IO.File]::Create($icono))
$w.Write([byte[]](0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 1, 0, 32, 0))
$w.Write([int]$png.Length); $w.Write([int]22); $w.Write($png.ToArray()); $w.Close()

# El proyecto completo (sin claves ni datos) viaja dentro del programa.
& "$PSScriptRoot\..\herramientas\empaquetar-skill.ps1"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = "$env:TEMP\karenvision-proyecto.zip"
Remove-Item $zip -ErrorAction SilentlyContinue
[IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path "$PSScriptRoot\..\skill").Path, $zip)

New-Item -ItemType Directory -Force "$PSScriptRoot\..\Instalador" | Out-Null

& $csc /nologo /resource:"$zip,proyecto.zip" /resource:"$PSScriptRoot\guia.html,guia.html" /reference:System.IO.Compression.dll /codepage:65001 /target:winexe /win32manifest:$manifiesto /win32icon:$icono /out:"$PSScriptRoot\..\Instalador\KarenVisionSupport.exe" `
    /resource:"$PSScriptRoot\conector.ps1,conector.ps1" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll `
    "$PSScriptRoot\SoporteIT.cs" "$PSScriptRoot\RustDesk.cs" "$PSScriptRoot\Interfaz.cs" "$PSScriptRoot\Servidor.cs"
if ($LASTEXITCODE -ne 0) { throw 'Error al compilar' }
Write-Host "Creado: Instalador\KarenVisionSupport.exe"
