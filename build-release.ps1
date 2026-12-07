<#
.SYNOPSIS
    一键构建独立稳定发布版到 dist\LiquidBattery.exe（内嵌前端资源、复用系统 .NET 10 运行时、自动停止旧进程并可选注册开机自启）
#>
param(
    [switch]$Launch,
    [switch]$EnableAutoStart
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$frontendDir = Join-Path $root 'frontend'
$backendDir = Join-Path $root 'backend'
$distDir = Join-Path $root 'dist'

Write-Host "[1/3] 构建 React + Framer Motion 前端到 backend/wwwroot..." -ForegroundColor Cyan
Push-Location $frontendDir
try {
    npm run build
} finally {
    Pop-Location
}

Write-Host "[2/3] 停止正在运行的旧 LiquidBattery 实例（如有）..." -ForegroundColor Yellow
Get-Process LiquidBattery -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 350

Write-Host "[3/3] 发布 .NET 10 Release 客户端到 dist\ 目录..." -ForegroundColor Green
Push-Location $backendDir
try {
    dotnet publish -c Release -o $distDir --no-self-contained
} finally {
    Pop-Location
}

$exe = Join-Path $distDir "LiquidBattery.exe"
Write-Host "`n发布完成！稳定路径: $exe" -ForegroundColor Green

if ($Launch) {
    $argsList = @()
    if ($EnableAutoStart) { $argsList += "--enable-autostart" }
    if ($argsList.Count -gt 0) {
        Start-Process -FilePath $exe -ArgumentList $argsList
    } else {
        Start-Process -FilePath $exe
    }
    Write-Host "已静默启动至右下角系统托盘。" -ForegroundColor Cyan
}
