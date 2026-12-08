# start-all.ps1 로 기동한 프로세스 종료
$pidFile = Join-Path (Split-Path $PSScriptRoot -Parent) 'logs\pids.txt'
if (-not (Test-Path $pidFile)) { Write-Host '실행 중인 서비스 정보가 없습니다.'; return }
Get-Content $pidFile | ForEach-Object {
    $id, $name = $_ -split ' ', 2
    $p = Get-Process -Id $id -ErrorAction SilentlyContinue
    if ($p -and $p.ProcessName -eq 'java') { Stop-Process -Id $id; Write-Host "$name (pid=$id) 종료" }
}
Remove-Item $pidFile
