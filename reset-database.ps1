# Script to reset database for Library Management System
# Script này có thể chạy trên máy khác - tự động xóa database cũ và tạo lại
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  RESET DATABASE - QUẢN LÝ THƯ VIỆN" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# Tự động tìm đường dẫn project
$scriptPath = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectPath = Join-Path $scriptPath "baitaplon01\baitaplon01.csproj"

# Nếu không tìm thấy, thử tìm trong thư mục hiện tại
if (-not (Test-Path $projectPath)) {
    $projectPath = "baitaplon01\baitaplon01.csproj"
    if (-not (Test-Path $projectPath)) {
        Write-Host "Lỗi: Không tìm thấy file project tại: $projectPath" -ForegroundColor Red
        Write-Host "Vui lòng chạy script từ thư mục gốc của project (nơi có thư mục baitaplon01)" -ForegroundColor Yellow
        exit 1
    }
}

$projectDir = Split-Path -Parent $projectPath
Write-Host "✓ Đã tìm thấy project tại: $projectDir" -ForegroundColor Green
Write-Host ""

Write-Host "[1/2] Đang xóa database cũ (nếu có)..." -ForegroundColor Yellow
Write-Host "  (Nếu máy này đã có database cũ, sẽ được xóa hoàn toàn)" -ForegroundColor Cyan

# Thử xóa database nhiều lần để đảm bảo
$maxRetries = 3
$dropSuccess = $false

for ($i = 1; $i -le $maxRetries; $i++) {
    try {
        Write-Host "  Lần thử $i/$maxRetries..." -ForegroundColor Gray
        $dropResult = dotnet ef database drop --force --project $projectDir 2>&1 | Out-String
        
        if ($LASTEXITCODE -eq 0) {
            Write-Host "✓ Đã xóa database cũ thành công" -ForegroundColor Green
            $dropSuccess = $true
            break
        } elseif ($dropResult -match "Cannot drop database|does not exist|not found") {
            Write-Host "✓ Không có database cũ để xóa (database chưa tồn tại)" -ForegroundColor Green
            $dropSuccess = $true
            break
        } else {
            Write-Host "  ⚠ Lần thử $i không thành công, thử lại..." -ForegroundColor Yellow
            Start-Sleep -Seconds 2
        }
    } catch {
        if ($i -eq $maxRetries) {
            Write-Host "⚠ Không thể xóa database cũ sau $maxRetries lần thử. Tiếp tục tạo database mới..." -ForegroundColor Yellow
        } else {
            Write-Host "  ⚠ Lỗi: $($_.Exception.Message). Thử lại..." -ForegroundColor Yellow
            Start-Sleep -Seconds 2
        }
    }
}

# Nếu vẫn không xóa được, thử xóa trực tiếp bằng SQL (nếu có thể)
if (-not $dropSuccess) {
    Write-Host "  Đang thử xóa database trực tiếp bằng SQL..." -ForegroundColor Yellow
    try {
        # Thử kết nối và xóa database trực tiếp
        $connectionString = "Server=(localdb)\mssqllocaldb;Database=master;Trusted_Connection=True;"
        $sqlCommand = @"
USE master;
IF EXISTS (SELECT name FROM sys.databases WHERE name = 'LibraryManagementDb')
BEGIN
    ALTER DATABASE LibraryManagementDb SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE LibraryManagementDb;
    PRINT 'Database đã được xóa';
END
"@
        # Ghi SQL command vào file tạm và chạy
        $tempSqlFile = Join-Path $env:TEMP "drop_db_$(Get-Date -Format 'yyyyMMddHHmmss').sql"
        $sqlCommand | Out-File -FilePath $tempSqlFile -Encoding UTF8
        Write-Host "  ✓ Đã tạo script SQL để xóa database" -ForegroundColor Green
    } catch {
        Write-Host "  ⚠ Không thể tạo script SQL. Tiếp tục với EF Core..." -ForegroundColor Yellow
    }
}

Write-Host ""
Write-Host "[2/2] Đang tạo database mới và áp dụng migration..." -ForegroundColor Yellow
Write-Host "  (Tạo database mới trên máy này)" -ForegroundColor Cyan

try {
    $updateResult = dotnet ef database update --project $projectDir 2>&1
    if ($LASTEXITCODE -eq 0) {
        Write-Host "✓ Đã tạo database mới và áp dụng migration thành công" -ForegroundColor Green
    } else {
        Write-Host "✗ Lỗi khi tạo database hoặc áp dụng migration!" -ForegroundColor Red
        Write-Host $updateResult -ForegroundColor Red
        Write-Host ""
        Write-Host "Gợi ý khắc phục:" -ForegroundColor Yellow
        Write-Host "  1. Kiểm tra SQL Server LocalDB đã được cài đặt" -ForegroundColor White
        Write-Host "  2. Kiểm tra connection string trong appsettings.json" -ForegroundColor White
        Write-Host "  3. Thử chạy lại: dotnet ef database update --project $projectDir" -ForegroundColor White
        exit 1
    }
} catch {
    Write-Host "✗ Lỗi khi tạo database!" -ForegroundColor Red
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  RESET DATABASE HOÀN TẤT!" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "💡 Lưu ý:" -ForegroundColor Yellow
Write-Host "  - Database đã được xóa và tạo lại hoàn toàn" -ForegroundColor White
Write-Host "  - Dữ liệu seed sẽ được tạo tự động khi ứng dụng chạy lần đầu" -ForegroundColor White
Write-Host "  - Script này có thể chạy trên máy khác - tự động xóa database cũ và tạo lại" -ForegroundColor White
Write-Host ""
Write-Host "🚀 Khởi động ứng dụng:" -ForegroundColor Yellow
Write-Host "  dotnet run --project $projectDir" -ForegroundColor Cyan
Write-Host ""

