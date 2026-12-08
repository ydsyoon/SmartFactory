# infra/.env 값을 현재 PowerShell 세션 환경변수로 로드
# 사용법: . .\scripts\load-env.ps1
$envFile = Join-Path $PSScriptRoot '..\infra\.env'
if (-not (Test-Path $envFile)) {
    throw "infra\.env 가 없습니다. infra\.env.example 을 복사해 생성하세요."
}
Get-Content $envFile | Where-Object { $_ -match '^\s*[^#].*=' } | ForEach-Object {
    $name, $value = $_ -split '=', 2
    Set-Item -Path "Env:$($name.Trim())" -Value $value.Trim()
}

$jdk = Get-ChildItem 'C:\Program Files\Eclipse Adoptium' -Directory -ErrorAction SilentlyContinue |
    Where-Object Name -like 'jdk-21*' | Select-Object -First 1
if ($jdk) {
    $env:JAVA_HOME = $jdk.FullName
    $env:Path = "$($jdk.FullName)\bin;$env:Path"
}
Write-Host "환경변수 로드 완료 (JAVA_HOME=$env:JAVA_HOME)"
