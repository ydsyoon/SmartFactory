# start-all.ps1 로 기동한 프로세스 종료
# pids.txt 가 덮어써져 추적이 끊긴 이전 실행도 정리하도록, 이 저장소 jar 를 실행 중인 java 프로세스도 함께 종료
$root = Split-Path $PSScriptRoot -Parent
$pidFile = Join-Path $root 'logs\pids.txt'
$stopped = @{}
if (Test-Path $pidFile) {
    Get-Content $pidFile | ForEach-Object {
        $id, $name = $_ -split ' ', 2
        $p = Get-Process -Id $id -ErrorAction SilentlyContinue
        if ($p -and $p.ProcessName -eq 'java') { Stop-Process -Id $id; $stopped[[int]$id] = $true; Write-Host "$name (pid=$id) 종료" }
    }
    Remove-Item $pidFile
}
$libs = [regex]::Escape((Join-Path $root 'backend')) + '\\([\w-]+)\\build\\libs\\'
Get-CimInstance Win32_Process -Filter "Name='java.exe'" | ForEach-Object {
    if ($_.CommandLine -match $libs -and -not $stopped[[int]$_.ProcessId]) {
        Stop-Process -Id $_.ProcessId -ErrorAction SilentlyContinue
        Write-Host "$($Matches[1]) (pid=$($_.ProcessId)) 종료 (추적되지 않던 이전 실행)"
        $stopped[[int]$_.ProcessId] = $true
    }
}
if ($stopped.Count -eq 0) { Write-Host '실행 중인 서비스가 없습니다.' }
