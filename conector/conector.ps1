# Escucha SOLO en 127.0.0.1: se llega por el tunel TCP de RustDesk. Cada orden debe venir firmada.
param([int]$Puerto = 8771)
$ErrorActionPreference = 'Stop'
$utf8 = New-Object Text.UTF8Encoding $false
$clave = (Get-Content "$PSScriptRoot\clave.txt" -Raw).Trim()
$hmac = New-Object Security.Cryptography.HMACSHA256 (, $utf8.GetBytes($clave))
function Get-Firma([string]$texto) {
    -join ($hmac.ComputeHash($utf8.GetBytes($texto)) | ForEach-Object { $_.ToString('x2') })
}
while ($true) {
    try {
        $servidor = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $Puerto)
        $servidor.Start()
        break
    } catch { Start-Sleep -Seconds 10 }
}
while ($true) {
    $cliente = $servidor.AcceptTcpClient()
    try {
        $flujo = $cliente.GetStream()
        $flujo.ReadTimeout = 15000
        $lector = New-Object IO.StreamReader($flujo, $utf8)
        $escritor = New-Object IO.StreamWriter($flujo, $utf8)
        $escritor.NewLine = "`n"; $escritor.AutoFlush = $true
        $nonce = [guid]::NewGuid().ToString('N')
        $escritor.WriteLine("SOPORTE1 $nonce")
        $linea = $lector.ReadLine()
        if (-not $linea) { continue }
        $b64, $firma = $linea.Split(' ')
        if ($firma -cne (Get-Firma "$nonce $b64")) { continue }
        $comando = $utf8.GetString([Convert]::FromBase64String($b64))
        Add-Content "$PSScriptRoot\actividad.log" "$(Get-Date -Format s) $comando" -Encoding UTF8
        $ok = 1
        try {
            $job = Start-Job -ScriptBlock ([scriptblock]::Create("& {`n$comando`n} 2>&1 | Out-String -Width 200"))
            if (-not (Wait-Job $job -Timeout 600)) { Stop-Job $job; throw 'Tiempo agotado (10 minutos)' }
            $salida = (Receive-Job $job 2>&1 | ForEach-Object { "$_" }) -join "`n"
            if ($job.State -eq 'Failed') { $ok = 0; $salida += "$($job.ChildJobs[0].JobStateInfo.Reason.Message)" }
            Remove-Job $job -Force
        } catch { $ok = 0; $salida = "$_" }
        $res = [Convert]::ToBase64String($utf8.GetBytes("$salida"))
        $escritor.WriteLine("$ok $res $(Get-Firma "$nonce r $ok $res")")
    } catch {
        Add-Content "$PSScriptRoot\actividad.log" "$(Get-Date -Format s) ERROR $_" -Encoding UTF8
    } finally { $cliente.Close() }
}
