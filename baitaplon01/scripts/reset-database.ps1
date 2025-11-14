# Script to reset database
Write-Host "Resetting database..." -ForegroundColor Yellow

# Stop the application if running
Get-Process -Name "baitaplon01" -ErrorAction SilentlyContinue | Stop-Process -Force

# Drop and recreate database using EF Core
Write-Host "Dropping database..." -ForegroundColor Yellow
dotnet ef database drop --force

Write-Host "Creating database with migrations..." -ForegroundColor Yellow
dotnet ef database update

Write-Host "Database reset completed!" -ForegroundColor Green

