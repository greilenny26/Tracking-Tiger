# Casos de la auditoria de la Asignacion 3. Uso, desde la raiz del repositorio:
#   powershell -ExecutionPolicy Bypass -File docs\auditoria-asignacion-3.ps1
# Compila en una carpeta temporal y usa una base de datos nueva: no toca la tuya. Solo valores de ejemplo.
$S = Join-Path $env:TEMP 'tt-auditoria'
dotnet build "$PSScriptRoot\..\src\TrackingTiger" -o "$S\out" --nologo -v q
# Las claves son las de ejemplo de .env.example (nunca las de .env).
$ejemplo = @{}; Get-Content "$PSScriptRoot\..\.env.example" | Where-Object { $_ -match '^(\w+)=(.*)$' } | ForEach-Object { $ejemplo[$Matches[1]] = $Matches[2] }
$env:TASA_CAMBIO_API_KEY = $ejemplo.TASA_CAMBIO_API_KEY
$dll = "$S\out\TrackingTiger.dll"
Remove-Item "$S\auditoria.db*" -ErrorAction SilentlyContinue
$env:DB_RUTA = "$S\auditoria.db"
$env:SMTP_HOST = 'consola'; $env:SMTP_USUARIO = 'usuario@ejemplo.test'; $env:SMTP_CLAVE = $ejemplo.SMTP_CLAVE; $env:SMTP_REMITENTE = 'usuario@ejemplo.test'
$env:APP_URL_BASE = 'http://localhost:5077'
$env:ADMIN_CORREO_INICIAL = 'admin@ejemplo.test'; $env:ADMIN_CLAVE_INICIAL = $ejemplo.ADMIN_CLAVE_INICIAL
$env:ASPNETCORE_URLS = 'http://localhost:5077'
$env:Logging__LogLevel__Default = 'Warning'; ${env:Logging__LogLevel__Microsoft.EntityFrameworkCore} = 'Warning'
$base = 'http://localhost:5077/api'

dotnet $dll crear-admin
$app = Start-Process dotnet -ArgumentList "`"$dll`"" -PassThru -WindowStyle Hidden -WorkingDirectory "$S\out" -RedirectStandardOutput "$S\app.log"
Add-Type -AssemblyName System.Net.Http
$http = [System.Net.Http.HttpClient]::new()

function New-Peticion($metodo, $ruta, $token, $cuerpo) {
    $m = [System.Net.Http.HttpRequestMessage]::new([System.Net.Http.HttpMethod]::new($metodo), "$base/$ruta")
    if ($token) { $m.Headers.Add('Authorization', "Bearer $token") }
    if ($cuerpo) { $m.Content = [System.Net.Http.StringContent]::new($cuerpo, [Text.Encoding]::UTF8, 'application/json') }
    $m
}
function Invoke-Api($metodo, $ruta, $token, $cuerpo, [switch]$Mudo) {
    $r = $http.SendAsync((New-Peticion $metodo $ruta $token $cuerpo)).Result
    $t = $r.Content.ReadAsStringAsync().Result
    if (-not $Mudo) { Write-Host "$metodo $ruta $cuerpo -> $([int]$r.StatusCode) $t" }
    $t
}
function Invoke-Paralelo($peticiones) {
    $tareas = foreach ($p in $peticiones) { $http.SendAsync((New-Peticion $p[0] $p[1] $p[2] $p[3])) }
    foreach ($t in $tareas) { $r = $t.Result; Write-Host "  $([int]$r.StatusCode) $($r.Content.ReadAsStringAsync().Result)" }
}
foreach ($i in 1..40) { try { $null = $http.GetAsync("$base/auth/yo").Result; if ($?) { break } } catch {}; Start-Sleep -Milliseconds 500 }

$nombres = 'ana', 'beto'
foreach ($n in $nombres) { $null = Invoke-Api POST auth/registro $null "{`"nombre`":`"$n`",`"correo`":`"$n@ejemplo.test`",`"contrasena`":`"$($ejemplo.ADMIN_CLAVE_INICIAL)`"}" }
$salida = dotnet $dll enviar-correos | Out-String
foreach ($m in [regex]::Matches($salida, 'activar\?token=([^\s]+)')) { $null = Invoke-Api GET "auth/activar?token=$($m.Groups[1].Value)" -Mudo }
function Get-Token($c) { (Invoke-Api POST auth/login $null "{`"correo`":`"$c@ejemplo.test`",`"contrasena`":`"$($ejemplo.ADMIN_CLAVE_INICIAL)`"}" -Mudo | ConvertFrom-Json) }
$login = Get-Token admin; Write-Host "login: $($login.PSObject.Properties.Name -join ',')"
$A = $login.token; $ana = (Get-Token ana).token; $beto = (Get-Token beto).token

Write-Host "`n=== 1. Solicitudes simultaneas iguales"
$permiso = '{"permiso":"levantar-bloqueo-total","permisoSolicitado":"levantar-bloqueo-total"}'
Invoke-Paralelo @(1..6 | ForEach-Object { , @('POST', 'permisos/solicitudes', $ana, $permiso) })
$null = Invoke-Api GET permisos/solicitudes/pendientes $A
$null = Invoke-Api GET notificaciones $A

Write-Host "`n=== 2. Aprobar y rechazar a la vez"
foreach ($v in 1..4) {
    $r = Invoke-Api POST permisos/solicitudes $beto $permiso -Mudo | ConvertFrom-Json
    $lista = Invoke-Api GET permisos/solicitudes/mias $beto -Mudo | ConvertFrom-Json
    $id = @($lista | Where-Object estado -eq 'Pendiente')[0].id
    if (-not $id) { break }
    Write-Host "solicitud $id"
    Invoke-Paralelo @( @('POST', "permisos/solicitudes/$id/aprobar", $A, '{"minutosVigencia":1}'), @('POST', "permisos/solicitudes/$id/rechazar", $A, '{"motivo":"no"}') )
    $null = Invoke-Api GET permisos/solicitudes/mias $beto
    $null = Invoke-Api GET notificaciones $beto
    break
}

Write-Host "`n=== 3. Acceso a notificaciones ajenas / entradas"
$nA = (Invoke-Api GET notificaciones $A -Mudo | ConvertFrom-Json) | ForEach-Object { $_ } | Select-Object -First 1
$null = Invoke-Api POST "notificaciones/$($nA.id)/leer" $beto
$null = Invoke-Api POST notificaciones/999999/leer $beto
$null = Invoke-Api POST notificaciones/-1/leer $beto
$null = Invoke-Api GET "notificaciones?leida=abc" $beto
$null = Invoke-Api PUT notificaciones/preferencias $beto '{}'
$null = Invoke-Api PUT notificaciones/preferencias $beto '{"correo":"si"}'
$null = Invoke-Api PUT notificaciones/preferencias $beto

Write-Host "`n=== 4. Bloqueo Suave con transacciones simultaneas"
$null = Invoke-Api POST tarjetas $A '{"titular":"Cliente","ultimosCuatro":"1234","limiteCredito":1000}'
foreach ($i in 1..3) { $null = Invoke-Api POST tarjetas/1/transacciones $A '{"monto":5000,"comercio":"Tienda Uno"}' -Mudo }
$null = Invoke-Api POST tarjetas/1/reconocer $ana
Start-Sleep -Seconds 1
Invoke-Paralelo @(1..10 | ForEach-Object { , @('POST', 'tarjetas/1/transacciones', $A, '{"monto":5000,"comercio":"Tienda Uno"}') }) | Out-Null
$null = Invoke-Api GET tarjetas/1/historial $A
$null = Invoke-Api GET notificaciones $ana

Write-Host "`n=== 5. Reportes"
foreach ($c in 'tienda uno', 'TIENDA UNO', 'Tienda  Uno', '  Tienda Uno  ') { $null = Invoke-Api POST tarjetas/1/transacciones $A "{`"monto`":10,`"comercio`":`"$c`"}" -Mudo }
$hoy = [DateTime]::UtcNow.ToString('yyyy-MM-dd')
$null = Invoke-Api GET reportes/tarjetas/riesgo-por-comercio $A
$null = Invoke-Api GET "reportes/tarjetas/riesgo-por-comercio?desde=2000-01-01&hasta=2000-01-02" $A
$null = Invoke-Api GET "reportes/tarjetas/riesgo-por-comercio?desde=$hoy&hasta=$hoy" $A
$null = Invoke-Api GET "reportes/tarjetas/riesgo-por-comercio?desde=9999-12-31&hasta=9999-12-31" $A
$null = Invoke-Api GET "reportes/tarjetas/riesgo-por-comercio?desde=31-12-2026" $A
$null = Invoke-Api GET "reportes/solicitudes-permiso?desde=2026-12-31&hasta=2026-01-01" $A
$null = Invoke-Api GET "reportes/solicitudes-permiso?desd=2030-01-01" $A
$null = Invoke-Api GET "reportes/solicitudes-permiso?usuarioId=1" $beto
$null = Invoke-Api GET "reportes/tarjetas/riesgo-por-comercio" $beto

Write-Host "`n=== 6. Fechas"
$null = Invoke-Api GET notificaciones $beto
$null = Invoke-Api GET "correos?estado=7" $A
$null = Invoke-Api GET "correos?estado=Enviado" $beto

Write-Host "`n=== 7. Destinatarios invalidos"
foreach ($d in 'no-es-un-correo', 'a@', '@@@', 'uno@x.test, dos@x.test', '') { Write-Host "encolar-prueba '$d':"; dotnet $dll encolar-prueba $d }
dotnet $dll enviar-correos | Select-String 'Para:|enviados|pendientes' | Select-Object -Last 8
$null = Invoke-Api GET "correos?estado=Fallido" $A

Write-Host "`n=== 8. Remitente mal configurado / servidor apagado"
dotnet $dll encolar-prueba valido@ejemplo.test
$env:SMTP_HOST = '127.0.0.1'; $env:SMTP_PORT = '1'; $env:SMTP_REMITENTE = 'mal remitente'
foreach ($i in 1..3) { dotnet $dll enviar-correos }
$null = Invoke-Api GET "correos?estado=Fallido" $A

Stop-Process -Id $app.Id -Force
Write-Host "`n=== Errores en el registro del servidor"
Select-String -Path "$S\app.log" -Pattern '^(fail|crit)|Exception' | Select-Object -First 15 | ForEach-Object Line
