# Script để chạy ứng dụng với ngrok tự động
# Yêu cầu: Đã cài đặt ngrok và cấu hình authtoken

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  START APP WITH NGROK" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# Kiểm tra ngrok
Write-Host "[1/4] Kiểm tra ngrok..." -ForegroundColor Yellow
try {
    $ngrokVersion = ngrok version 2>&1
    if ($LASTEXITCODE -ne 0) {
        Write-Host "✗ ngrok chưa được cài đặt hoặc chưa có trong PATH" -ForegroundColor Red
        Write-Host "Vui lòng:" -ForegroundColor Yellow
        Write-Host "  1. Tải ngrok từ: https://ngrok.com/download" -ForegroundColor White
        Write-Host "  2. Giải nén và thêm vào PATH hoặc đặt trong thư mục này" -ForegroundColor White
        Write-Host "  3. Cấu hình authtoken: ngrok config add-authtoken YOUR_TOKEN" -ForegroundColor White
        exit 1
    }
    Write-Host "✓ ngrok đã được cài đặt" -ForegroundColor Green
} catch {
    Write-Host "✗ Không thể kiểm tra ngrok" -ForegroundColor Red
    exit 1
}

# Kiểm tra project
$projectPath = ".\baitaplon01\baitaplon01.csproj"
if (-not (Test-Path $projectPath)) {
    Write-Host "✗ Không tìm thấy project tại: $projectPath" -ForegroundColor Red
    exit 1
}

# Đọc port từ launchSettings.json
Write-Host ""
Write-Host "[2/4] Đọc cấu hình port..." -ForegroundColor Yellow
$launchSettingsPath = ".\baitaplon01\Properties\launchSettings.json"
$port = 7077  # Default

if (Test-Path $launchSettingsPath) {
    try {
        $launchSettings = Get-Content $launchSettingsPath | ConvertFrom-Json
        $httpsPort = $launchSettings.profiles.'baitaplon01'.applicationUrl -split ';' | Where-Object { $_ -like '*https*' } | ForEach-Object { ($_ -split ':')[-1] }
        if ($httpsPort) {
            $port = $httpsPort
        }
    } catch {
        Write-Host "⚠ Không thể đọc launchSettings.json, sử dụng port mặc định: $port" -ForegroundColor Yellow
    }
}

Write-Host "✓ Sử dụng port: $port" -ForegroundColor Green

# Build project
Write-Host ""
Write-Host "[3/4] Build project..." -ForegroundColor Yellow
try {
    Set-Location .\baitaplon01
    dotnet build --no-incremental | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Host "✗ Build thất bại" -ForegroundColor Red
        exit 1
    }
    Write-Host "✓ Build thành công" -ForegroundColor Green
} catch {
    Write-Host "✗ Lỗi khi build" -ForegroundColor Red
    exit 1
}

# Chạy ngrok và app
Write-Host ""
Write-Host "[4/4] Khởi động ngrok và ứng dụng..." -ForegroundColor Yellow
Write-Host ""
Write-Host "⚠ Lưu ý:" -ForegroundColor Yellow
Write-Host "  - ngrok sẽ chạy trong một cửa sổ riêng" -ForegroundColor White
Write-Host "  - Copy URL từ ngrok và cấu hình trong PayOS Dashboard" -ForegroundColor White
Write-Host "  - Webhook URL: https://YOUR_NGROK_URL.ngrok-free.app/Payment/Webhook" -ForegroundColor White
Write-Host ""

# Start ngrok trong background
$ngrokProcess = Start-Process -FilePath "ngrok" -ArgumentList "http $port" -PassThru -WindowStyle Normal

Start-Sleep -Seconds 3

# Đợi ngrok khởi động và lấy URL
Write-Host "Đang lấy ngrok URL..." -ForegroundColor Cyan
Start-Sleep -Seconds 2

try {
    $ngrokApiResponse = Invoke-RestMethod -Uri "http://localhost:4040/api/tunnels" -ErrorAction SilentlyContinue
    if ($ngrokApiResponse.tunnels) {
        $ngrokUrl = $ngrokApiResponse.tunnels[0].public_url
        Write-Host ""
        Write-Host "========================================" -ForegroundColor Green
        Write-Host "  NGROK URL:" -ForegroundColor Green
        Write-Host "  $ngrokUrl" -ForegroundColor Cyan
        Write-Host "========================================" -ForegroundColor Green
        Write-Host ""
        Write-Host "📋 Cấu hình Webhook trong PayOS Dashboard:" -ForegroundColor Yellow
        Write-Host "  URL: $ngrokUrl/Payment/Webhook" -ForegroundColor Cyan
        Write-Host ""
        Write-Host "  Bước 1: Mở https://payos.vn/dashboard" -ForegroundColor White
        Write-Host "  Bước 2: Vào Cài đặt > Webhook" -ForegroundColor White
        Write-Host "  Bước 3: Thêm Webhook URL: $ngrokUrl/Payment/Webhook" -ForegroundColor White
        Write-Host "  Bước 4: Lưu lại" -ForegroundColor White
        Write-Host ""
    }
} catch {
    Write-Host "⚠ Không thể lấy ngrok URL tự động. Vui lòng mở http://localhost:4040 để xem" -ForegroundColor Yellow
}

# Chạy ứng dụng
Write-Host "Đang khởi động ứng dụng..." -ForegroundColor Cyan
Write-Host "Ứng dụng sẽ chạy tại: https://localhost:$port" -ForegroundColor Cyan
Write-Host ""
Write-Host "⚠ QUAN TRỌNG:" -ForegroundColor Yellow
Write-Host "  1. Copy ngrok URL ở trên" -ForegroundColor White
Write-Host "  2. Vào PayOS Dashboard: https://payos.vn/dashboard" -ForegroundColor White
Write-Host "  3. Cài đặt > Webhook > Thêm: $ngrokUrl/Payment/Webhook" -ForegroundColor White
Write-Host ""
Write-Host "Nhấn Ctrl+C để dừng cả ngrok và ứng dụng" -ForegroundColor Yellow
Write-Host ""

try {
    dotnet run
} finally {
    # Dừng ngrok khi ứng dụng dừng
    if ($ngrokProcess -and !$ngrokProcess.HasExited) {
        Stop-Process -Id $ngrokProcess.Id -Force
        Write-Host "Đã dừng ngrok" -ForegroundColor Yellow
    }
}

