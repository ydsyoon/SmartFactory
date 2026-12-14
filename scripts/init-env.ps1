# infra\.env 를 infra\.env.example 기반으로 생성하고, 비어 있는 비밀번호/토큰을 강한 무작위 값으로 채운다.
# 사용법: powershell -ExecutionPolicy Bypass -File scripts\init-env.ps1 [-Force]
#   -Force : 기존 infra\.env 를 덮어쓴다 (DB 볼륨이 이미 만들어졌다면 기존 비밀번호와 달라지므로
#            docker compose down -v 로 볼륨을 지우거나 DB 계정 비밀번호를 직접 바꿔야 한다).
param([switch]$Force)
$ErrorActionPreference = 'Stop'

$infra = Join-Path $PSScriptRoot '..\infra'
$example = Join-Path $infra '.env.example'
$target = Join-Path $infra '.env'
if ((Test-Path $target) -and -not $Force) {
    throw "infra\.env 가 이미 있습니다. 덮어쓰려면 -Force 를 지정하세요."
}

function New-Secret([int]$bytes = 24) {
    # URL/YAML/셸에 안전한 문자만 사용 (base64url, 패딩 제거)
    $raw = New-Object byte[] $bytes
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($raw) } finally { $rng.Dispose() }
    return [Convert]::ToBase64String($raw).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

$lengths = @{ JWT_SECRET = 48 }
$generated = @()
$lines = Get-Content $example -Encoding UTF8 | ForEach-Object {
    if ($_ -match '^\s*([A-Z0-9_]+)=\s*$') {
        $name = $Matches[1]
        $generated += $name
        $len = if ($lengths.ContainsKey($name)) { $lengths[$name] } else { 24 }
        "$name=$(New-Secret $len)"
    } else {
        $_
    }
}
[IO.File]::WriteAllLines((Resolve-Path $infra).Path + '\.env', [string[]]$lines, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "infra\.env 생성 완료. 무작위 값을 채운 항목: $($generated -join ', ')"
Write-Host "관리자/운영자 비밀번호는 infra\.env 의 APP_ADMIN_PASSWORD / APP_OPERATOR_PASSWORD 에서 확인하세요."