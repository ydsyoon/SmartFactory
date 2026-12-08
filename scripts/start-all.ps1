# 빌드된 jar 로 전체 서비스 기동 (인프라 docker compose 가 먼저 떠 있어야 함)
# 사용법: .\scripts\start-all.ps1 [-WithSimulator]
param([switch]$WithSimulator)
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'load-env.ps1')
$logDir = Join-Path $root 'logs'
New-Item -ItemType Directory -Force $logDir | Out-Null
$pidFile = Join-Path $logDir 'pids.txt'

function Start-SfService($name, $port) {
    $jar = Get-ChildItem (Join-Path $root "backend\$name\build\libs") -Filter "$name-*.jar" |
        Where-Object Name -notlike '*plain*' | Select-Object -First 1
    if (-not $jar) { throw "$name jar 가 없습니다. backend 에서 gradlew build 를 먼저 실행하세요." }
    $p = Start-Process "$env:JAVA_HOME\bin\java.exe" -ArgumentList '-jar', $jar.FullName `
        -WorkingDirectory $root -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $logDir "$name.out") -RedirectStandardError (Join-Path $logDir "$name.err")
    Add-Content $pidFile "$($p.Id) $name"
    if ($port) {
        $deadline = (Get-Date).AddSeconds(90)
        do {
            Start-Sleep 2
            $status = $null
            try { $status = (Invoke-WebRequest "http://localhost:$port/actuator/health" -UseBasicParsing -TimeoutSec 2).StatusCode }
            catch { if ($_.Exception.Response) { $status = [int]$_.Exception.Response.StatusCode } }
        } until ($status -or (Get-Date) -gt $deadline -or $p.HasExited)
        # 503 = 기동은 됐지만 의존 대상(DB/MQ/PLC 등) DOWN
        $state = switch ($status) { 200 { 'UP' } 503 { 'STARTED (health DOWN - 의존 대상 확인)' } default { 'FAILED (logs 확인)' } }
        Write-Host ("{0,-14} pid={1,-6} port={2} {3}" -f $name, $p.Id, $port, $state)
    } else {
        Write-Host ("{0,-14} pid={1}" -f $name, $p.Id)
    }
}

Remove-Item $pidFile -ErrorAction SilentlyContinue
Start-SfService 'core-api' 8080       # Flyway 마이그레이션을 수행하므로 가장 먼저
Start-SfService 'eai-hub' 8081
Start-SfService 'batch-monitor' 8082
Start-SfService 'tag-gateway' 8084
if ($WithSimulator) {
    Start-SfService 'simulator' $null   # Modbus 슬레이브(5020)를 먼저 띄운 뒤 plc-connector 기동
    Start-Sleep 5
}
Start-SfService 'plc-connector' 8083
Write-Host "중지: .\scripts\stop-all.ps1"
