<#
.SYNOPSIS
    一键开发启动脚本（前端 Vite HMR 热更新 + 后端 dotnet watch 修改代码自动重启）
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$frontendDir = Join-Path $root 'frontend'
$backendDir = Join-Path $root 'backend'

Write-Host "[LiquidBattery] 正在启动前端 Vite HMR 热更新服务 (http://localhost:5179)..." -ForegroundColor Cyan
$viteProc = Start-Process -FilePath "npm.cmd" -ArgumentList "run", "dev" -WorkingDirectory $frontendDir -PassThru -NoNewWindow

try {
    # 等待 Vite 端口就绪
    $ready = $false
    for ($i = 0; $i -lt 30; $i++) {
        try {
            $resp = Invoke-WebRequest -Uri "http://localhost:5179" -UseBasicParsing -TimeoutSec 1 -ErrorAction Stop
            if ($resp.StatusCode -eq 200) { $ready = $true; break }
        } catch {
            Start-Sleep -Milliseconds 300
        }
    }

    if (-not $ready) {
        Write-Warning "Vite 启动较慢，仍继续启动后端..."
    }

    Write-Host "[LiquidBattery] 启动 .NET 10 后端 (dotnet watch：修改任意 .cs 文件将自动编译并重启应用)..." -ForegroundColor Green
    $env:LIQUID_DEV_URL = "http://localhost:5179"
    Push-Location $backendDir
    try {
        dotnet watch run --non-interactive -- --show
    } finally {
        Pop-Location
    }
} finally {
    if ($viteProc -and -not $viteProc.HasExited) {
        Write-Host "[LiquidBattery] 正在停止前端 Vite 进程..." -ForegroundColor Yellow
        Stop-Process -Id $viteProc.Id -Force -ErrorAction SilentlyContinue
    }
}
