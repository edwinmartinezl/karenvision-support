# Acceso al panel desde la consola (lo usa Claude Code). Requiere el servidor activo.
#   .\soporte.ps1 equipos [filtro]
#   .\soporte.ps1 agregar "SOPORTE1:..."
#   .\soporte.ps1 ejecutar <nombre o ID> "comando PowerShell"
#   .\soporte.ps1 bitacora <nombre o ID>
#   .\soporte.ps1 nota <nombre o ID> "hallazgo o trabajo hecho"
#   .\soporte.ps1 pin                       crea o cambia el PIN (se escribe oculto)
#   .\soporte.ps1 critico <nombre o ID>     marca un equipo: exigira el PIN
#   .\soporte.ps1 ejecutar <ID> "..." -Pin 0000   en equipos criticos
#   .\soporte.ps1 renombrar <ID> "nombre nuevo"
#   .\soporte.ps1 chat <nombre o ID>
#   .\soporte.ps1 enviar <nombre o ID> "mensaje"
param(
    [ValidateSet('equipos', 'chat', 'enviar', 'ejecutar', 'agregar', 'nota', 'bitacora', 'pin', 'critico', 'renombrar')][string]$Accion = 'equipos',
    [string]$Equipo,
    [string]$Texto,
    [string]$Pin
)
$base = 'http://127.0.0.1:8770'

function Get-Api($ruta) {
    $r = Invoke-WebRequest "$base$ruta" -UseBasicParsing
    [Text.Encoding]::UTF8.GetString($r.RawContentStream.ToArray()) | ConvertFrom-Json
}
function Send-Api($ruta, $datos) {
    $json = $datos | ConvertTo-Json
    Invoke-RestMethod "$base$ruta" -Method Post -Headers @{ 'X-Panel' = '1' } `
        -Body ([Text.Encoding]::UTF8.GetBytes($json))
}

function Read-Pin($mensaje) {
    $s = Read-Host $mensaje -AsSecureString
    (New-Object Net.NetworkCredential('', $s)).Password
}
if ($Accion -eq 'pin') {
    $actual = if (Test-Path "$PSScriptRoot\data\pin.json") { Read-Pin 'PIN actual' } else { '' }
    $nuevo = Read-Pin 'PIN nuevo (4 digitos)'
    if ($nuevo -ne (Read-Pin 'Repite el PIN nuevo')) { throw 'No coinciden' }
    Send-Api '/api/pin' @{ nuevo = $nuevo; actual = $actual } | Out-Null
    'PIN guardado.'
    return
}
if ($Accion -eq 'agregar') { Send-Api '/api/agregar' @{ codigo = $Equipo }; return }

$todos = (Get-Api '/api/datos').equipos.PSObject.Properties.Value
if ($Accion -eq 'equipos') {
    $todos | Where-Object { "$($_.nombre) $($_.usuario) $($_.id)" -like "*$Equipo*" } |
        Sort-Object nombre | Format-Table nombre, usuario, sistema, id, enLinea, departamento, motor
    return
}

$e = @($todos | Where-Object { $_.id -eq $Equipo -or $_.nombre -eq $Equipo })
if ($e.Count -ne 1) { throw "Equipo no encontrado o repetido (usa el ID): $Equipo" }
$id = $e[0].id

if ($Accion -eq 'nota') { Send-Api '/api/equipo' @{ id = $id; nota = $Texto } | Out-Null; return }
if ($Accion -eq 'bitacora') {
    Get-ChildItem "$PSScriptRoot\..\bitacora\*-$id.md" -ErrorAction SilentlyContinue |
        Get-Content -Encoding UTF8 -Tail 80
    return
}

if ($Accion -eq 'renombrar') { Send-Api '/api/equipo' @{ id = $id; nombre = $Texto } | Out-Null; "Nombre: $Texto"; return }
if ($Accion -eq 'critico') { Send-Api '/api/equipo' @{ id = $id; critico = $true } | Out-Null; 'Marcado como critico.'; return }

if ($Accion -eq 'ejecutar') {
    $r = Send-Api '/api/ejecutar' @{ id = $id; comando = $Texto; pin = $Pin }
    foreach ($i in 1..300) {
        Start-Sleep -Seconds 2
        $t = Get-Api "/api/tarea?id=$($r.tarea)"
        if ($null -ne $t.ok) { $t.salida; return }
    }
    throw "Sin respuesta (tarea $($r.tarea))"
}

if ($Accion -eq 'enviar') {
    Send-Api '/api/chat' @{ id = $id; autor = 'Claude Code'; texto = $Texto } | Out-Null
    do { Start-Sleep -Seconds 2; $r = Get-Api "/api/chat?id=$id" } while ($r.escribiendo)
}

(Get-Api "/api/chat?id=$id").mensajes | Select-Object -Last 20 | ForEach-Object {
    "[$($_.autor)] $($_.texto)$(if ($_.adjunto) { " (adjunto: $($_.adjunto.nombre))" })"
}
