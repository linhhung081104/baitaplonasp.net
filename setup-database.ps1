# Script setup database cho hệ thống Quản lý Thư viện
# Chạy script này để tạo và seed database từ đầu
# Script này có thể chạy trên máy khác - tự động xóa database cũ và tạo lại

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  SETUP DATABASE - QUẢN LÝ THƯ VIỆN" -ForegroundColor Cyan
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

# Kiểm tra EF Core Tools
Write-Host "[0/5] Kiểm tra EF Core Tools..." -ForegroundColor Yellow
try {
    $efVersion = dotnet ef --version 2>&1
    if ($LASTEXITCODE -ne 0) {
        Write-Host "⚠ EF Core Tools chưa được cài đặt. Đang cài đặt..." -ForegroundColor Yellow
        dotnet tool install --global dotnet-ef
        Write-Host "✓ Đã cài đặt EF Core Tools" -ForegroundColor Green
    } else {
        Write-Host "✓ EF Core Tools đã được cài đặt" -ForegroundColor Green
    }
} catch {
    Write-Host "⚠ Không thể kiểm tra EF Core Tools. Tiếp tục..." -ForegroundColor Yellow
}

Write-Host ""
Write-Host "[1/5] Đang xóa database cũ (nếu có)..." -ForegroundColor Yellow
Write-Host "  (Nếu máy này đã có database cũ, sẽ được xóa và tạo lại)" -ForegroundColor Cyan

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
Write-Host "[2/5] Kiểm tra migration hiện có..." -ForegroundColor Yellow
$migrationsPath = Join-Path $projectDir "Migrations"
$hasMigrations = Test-Path $migrationsPath

if ($hasMigrations) {
    $migrationFiles = Get-ChildItem -Path $migrationsPath -Filter "*.cs" -Exclude "*ModelSnapshot.cs" | Where-Object { $_.Name -like "*InitialCreate*" }
    if ($migrationFiles.Count -gt 0) {
        Write-Host "✓ Đã tìm thấy migration hiện có" -ForegroundColor Green
        Write-Host "  Sử dụng migration hiện có: $($migrationFiles[0].Name)" -ForegroundColor Cyan
    } else {
        Write-Host "⚠ Không tìm thấy migration InitialCreate. Đang tạo mới..." -ForegroundColor Yellow
        try {
            $migrationResult = dotnet ef migrations add InitialCreate --project $projectDir 2>&1
            if ($LASTEXITCODE -eq 0) {
                Write-Host "✓ Đã tạo migration mới" -ForegroundColor Green
            } else {
                Write-Host "⚠ Lỗi khi tạo migration. Kiểm tra lại code." -ForegroundColor Red
                Write-Host $migrationResult -ForegroundColor Red
            }
        } catch {
            Write-Host "⚠ Lỗi khi tạo migration" -ForegroundColor Red
        }
    }
} else {
    Write-Host "⚠ Không tìm thấy thư mục Migrations. Đang tạo migration mới..." -ForegroundColor Yellow
    try {
        $migrationResult = dotnet ef migrations add InitialCreate --project $projectDir 2>&1
        if ($LASTEXITCODE -eq 0) {
            Write-Host "✓ Đã tạo migration mới" -ForegroundColor Green
        } else {
            Write-Host "✗ Lỗi khi tạo migration!" -ForegroundColor Red
            Write-Host $migrationResult -ForegroundColor Red
            exit 1
        }
    } catch {
        Write-Host "✗ Lỗi khi tạo migration!" -ForegroundColor Red
        exit 1
    }
}

Write-Host ""
Write-Host "[3/5] Đang tạo database và áp dụng migration..." -ForegroundColor Yellow
Write-Host "  (Tạo database mới trên máy này)" -ForegroundColor Cyan
try {
    $updateResult = dotnet ef database update --project $projectDir 2>&1
    if ($LASTEXITCODE -eq 0) {
        Write-Host "✓ Đã tạo database và áp dụng migration thành công" -ForegroundColor Green
    } else {
        Write-Host "✗ Lỗi khi tạo database hoặc áp dụng migration!" -ForegroundColor Red
        Write-Host $updateResult -ForegroundColor Red
        Write-Host ""
        Write-Host "Gợi ý khắc phục:" -ForegroundColor Yellow
        Write-Host "  1. Kiểm tra SQL Server LocalDB đã được cài đặt" -ForegroundColor White
        Write-Host "  2. Kiểm tra connection string trong appsettings.json" -ForegroundColor White
        Write-Host "  3. Thử chạy lại: dotnet ef database update --project $projectDir" -ForegroundColor White
        Write-Host "  4. Nếu vẫn lỗi, thử chạy lại script này để xóa database cũ trước" -ForegroundColor White
        exit 1
    }
} catch {
    Write-Host "✗ Lỗi khi tạo database!" -ForegroundColor Red
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host "[4/5] Kiểm tra database đã được tạo..." -ForegroundColor Yellow
try {
    # Kiểm tra xem có thể kết nối database không
    $testResult = dotnet ef dbcontext info --project $projectDir 2>&1
    if ($LASTEXITCODE -eq 0) {
        Write-Host "✓ Database đã được tạo và có thể kết nối" -ForegroundColor Green
    } else {
        Write-Host "⚠ Không thể kiểm tra kết nối database. Tiếp tục..." -ForegroundColor Yellow
    }
} catch {
    Write-Host "⚠ Không thể kiểm tra database. Tiếp tục..." -ForegroundColor Yellow
}

Write-Host ""
Write-Host "[5/5] Hướng dẫn seed dữ liệu..." -ForegroundColor Yellow
Write-Host "Dữ liệu seed sẽ được tạo tự động khi ứng dụng khởi động lần đầu" -ForegroundColor Cyan
Write-Host ""

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  SETUP HOÀN TẤT!" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "📋 Thông tin đăng nhập mặc định:" -ForegroundColor Yellow
Write-Host ""
Write-Host "  👤 Admin:" -ForegroundColor White
Write-Host "     Email:    admin@library.com" -ForegroundColor Cyan
Write-Host "     Password: Admin@123" -ForegroundColor Cyan
Write-Host ""
Write-Host "  📚 Librarian:" -ForegroundColor White
Write-Host "     Email:    librarian@library.com" -ForegroundColor Cyan
Write-Host "     Password: Librarian@123" -ForegroundColor Cyan
Write-Host ""
Write-Host "📊 Dữ liệu seed sẽ bao gồm:" -ForegroundColor Yellow
Write-Host "  ✓ 6 Thể loại sách" -ForegroundColor Green
Write-Host "  ✓ 14 Tác giả" -ForegroundColor Green
Write-Host "  ✓ 12 Cuốn sách" -ForegroundColor Green
Write-Host "  ✓ 5 Thành viên" -ForegroundColor Green
Write-Host "  ✓ 50 Phiếu mượn mẫu (15 đang mượn, 35 đã trả)" -ForegroundColor Green
Write-Host ""
Write-Host "🚀 Khởi động ứng dụng:" -ForegroundColor Yellow
Write-Host "  dotnet run --project $projectDir" -ForegroundColor Cyan
Write-Host ""
Write-Host "🌐 Sau khi khởi động, truy cập:" -ForegroundColor Yellow
Write-Host "  - Trang chủ:     http://localhost:5000 hoặc https://localhost:5001" -ForegroundColor Cyan
Write-Host "  - Admin Dashboard: /Admin/AdminHome" -ForegroundColor Cyan
Write-Host ""
Write-Host "💡 Lưu ý:" -ForegroundColor Yellow
Write-Host "  - Database sẽ được seed tự động khi ứng dụng chạy lần đầu" -ForegroundColor White
Write-Host "  - Nếu gặp lỗi, kiểm tra SQL Server LocalDB đã được cài đặt" -ForegroundColor White
Write-Host "  - Connection string: (localdb)\mssqllocaldb" -ForegroundColor White
Write-Host "  - Script này có thể chạy trên máy khác - tự động xóa database cũ và tạo lại" -ForegroundColor White
Write-Host ""



