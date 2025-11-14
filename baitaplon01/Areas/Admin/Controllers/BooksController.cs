using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using baitaplon01.Data;
using baitaplon01.Models;
using baitaplon01.Services;
using System.IO;

namespace baitaplon01.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Librarian")]
    public class BooksController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<BooksController> _logger;
        private readonly IWebHostEnvironment _environment;
        private readonly BookImageService _bookImageService;

        public BooksController(ApplicationDbContext context, ILogger<BooksController> logger, IWebHostEnvironment environment, BookImageService bookImageService)
        {
            _context = context;
            _logger = logger;
            _environment = environment;
            _bookImageService = bookImageService;
        }

        // GET: Admin/Books
        public async Task<IActionResult> Index(string searchString, int? categoryId, int? authorId)
        {
            var books = _context.Books
                .Include(b => b.Author)
                .Include(b => b.Category)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                books = books.Where(b => b.Title.Contains(searchString) 
                    || (b.ISBN != null && b.ISBN.Contains(searchString))
                    || (b.Description != null && b.Description.Contains(searchString)));
            }

            if (categoryId.HasValue)
            {
                books = books.Where(b => b.CategoryId == categoryId.Value);
            }

            if (authorId.HasValue)
            {
                books = books.Where(b => b.AuthorId == authorId.Value);
            }

            ViewData["Categories"] = new SelectList(_context.Categories, "Id", "Name", categoryId);
            ViewData["Authors"] = new SelectList(_context.Authors, "Id", "Name", authorId);

            return View(await books.OrderBy(b => b.Title).ToListAsync());
        }

        // GET: Admin/Books/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var book = await _context.Books
                .Include(b => b.Author)
                .Include(b => b.Category)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (book == null)
            {
                return NotFound();
            }

            return View(book);
        }

        // GET: Admin/Books/Create
        public IActionResult Create()
        {
            ViewData["AuthorId"] = new SelectList(_context.Authors, "Id", "Name");
            ViewData["CategoryId"] = new SelectList(_context.Categories, "Id", "Name");
            return View();
        }

        // POST: Admin/Books/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Title,ISBN,AuthorId,CategoryId,PublicationYear,Publisher,PageCount,Description,TotalCopies,Location,Price,ImageUrl")] Book book, IFormFile? imageFile)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    // Xử lý upload ảnh
                    if (imageFile != null && imageFile.Length > 0)
                    {
                        var imageUrl = await SaveImageAsync(imageFile);
                        if (!string.IsNullOrEmpty(imageUrl))
                        {
                            book.ImageUrl = imageUrl;
                        }
                    }

                    book.AvailableCopies = book.TotalCopies;
                    book.CreatedAt = DateTime.Now;
                    _context.Add(book);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Book {BookTitle} created successfully.", book.Title);
                    TempData["SuccessMessage"] = "Thêm sách thành công!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error creating book {BookTitle}.", book.Title);
                    ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi thêm sách.");
                }
            }
            ViewData["AuthorId"] = new SelectList(_context.Authors, "Id", "Name", book.AuthorId);
            ViewData["CategoryId"] = new SelectList(_context.Categories, "Id", "Name", book.CategoryId);
            return View(book);
        }

        // GET: Admin/Books/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var book = await _context.Books.FindAsync(id);
            if (book == null)
            {
                return NotFound();
            }
            ViewData["AuthorId"] = new SelectList(_context.Authors, "Id", "Name", book.AuthorId);
            ViewData["CategoryId"] = new SelectList(_context.Categories, "Id", "Name", book.CategoryId);
            return View(book);
        }

        // POST: Admin/Books/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Title,ISBN,AuthorId,CategoryId,PublicationYear,Publisher,PageCount,Description,TotalCopies,AvailableCopies,Location,Price,ImageUrl,CreatedAt")] Book book, IFormFile? imageFile)
        {
            if (id != book.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    var existingBook = await _context.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
                    
                    // Xử lý upload ảnh mới
                    if (imageFile != null && imageFile.Length > 0)
                    {
                        // Xóa ảnh cũ nếu có
                        if (existingBook != null && !string.IsNullOrEmpty(existingBook.ImageUrl))
                        {
                            DeleteImage(existingBook.ImageUrl);
                        }
                        
                        var imageUrl = await SaveImageAsync(imageFile);
                        if (!string.IsNullOrEmpty(imageUrl))
                        {
                            book.ImageUrl = imageUrl;
                        }
                    }
                    else if (existingBook != null)
                    {
                        // Giữ nguyên ảnh cũ nếu không upload ảnh mới
                        book.ImageUrl = existingBook.ImageUrl;
                    }

                    if (existingBook != null && book.TotalCopies != existingBook.TotalCopies)
                    {
                        var difference = book.TotalCopies - existingBook.TotalCopies;
                        book.AvailableCopies = Math.Max(0, book.AvailableCopies + difference);
                    }

                    book.UpdatedAt = DateTime.Now;
                    _context.Update(book);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Book {BookId} updated successfully.", id);
                    TempData["SuccessMessage"] = "Cập nhật sách thành công!";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException ex)
                {
                    if (!BookExists(book.Id))
                    {
                        return NotFound();
                    }
                    _logger.LogError(ex, "Concurrency error updating book {BookId}.", id);
                    ModelState.AddModelError(string.Empty, "Dữ liệu đã bị thay đổi. Vui lòng thử lại.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error updating book {BookId}.", id);
                    ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi cập nhật sách.");
                }
            }
            ViewData["AuthorId"] = new SelectList(_context.Authors, "Id", "Name", book.AuthorId);
            ViewData["CategoryId"] = new SelectList(_context.Categories, "Id", "Name", book.CategoryId);
            return View(book);
        }

        // GET: Admin/Books/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var book = await _context.Books
                .Include(b => b.Author)
                .Include(b => b.Category)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (book == null)
            {
                return NotFound();
            }

            return View(book);
        }

        // POST: Admin/Books/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var book = await _context.Books.FindAsync(id);
                if (book != null)
                {
                    // Xóa ảnh nếu có
                    if (!string.IsNullOrEmpty(book.ImageUrl))
                    {
                        DeleteImage(book.ImageUrl);
                    }

                    _context.Books.Remove(book);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Book {BookId} deleted successfully.", id);
                    TempData["SuccessMessage"] = "Xóa sách thành công!";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting book {BookId}.", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xóa sách.";
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: Admin/Books/AutoUpdateImages
        public async Task<IActionResult> AutoUpdateImages()
        {
            var books = await _context.Books
                .Include(b => b.Author)
                .Where(b => string.IsNullOrEmpty(b.ImageUrl))
                .ToListAsync();

            ViewBag.TotalBooks = books.Count;
            return View(books);
        }

        // POST: Admin/Books/AutoUpdateImages
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AutoUpdateImagesConfirmed()
        {
            var books = await _context.Books
                .Include(b => b.Author)
                .Where(b => string.IsNullOrEmpty(b.ImageUrl))
                .ToListAsync();

            int successCount = 0;
            int failCount = 0;
            var results = new List<string>();

            foreach (var book in books)
            {
                try
                {
                    // Tìm ảnh từ Google Books API
                    var imageUrl = await _bookImageService.GetBookImageUrlAsync(
                        book.ISBN, 
                        book.Title, 
                        book.Author?.Name
                    );

                    if (!string.IsNullOrEmpty(imageUrl))
                    {
                        book.ImageUrl = imageUrl;
                        book.UpdatedAt = DateTime.Now;
                        successCount++;
                        results.Add($"✓ {book.Title}: Đã tìm thấy ảnh");
                    }
                    else
                    {
                        failCount++;
                        results.Add($"✗ {book.Title}: Không tìm thấy ảnh");
                    }

                    // Delay để tránh rate limit
                    await Task.Delay(500);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error auto-updating image for book {BookId}", book.Id);
                    failCount++;
                    results.Add($"✗ {book.Title}: Lỗi - {ex.Message}");
                }
            }

            // Lưu các thay đổi
            if (successCount > 0)
            {
                await _context.SaveChangesAsync();
            }

            ViewBag.SuccessCount = successCount;
            ViewBag.FailCount = failCount;
            ViewBag.Results = results;
            ViewBag.TotalBooks = books.Count;

            TempData["SuccessMessage"] = $"Đã cập nhật ảnh cho {successCount}/{books.Count} sách";
            if (failCount > 0)
            {
                TempData["WarningMessage"] = $"Không tìm thấy ảnh cho {failCount} sách";
            }

            return View(books);
        }

        private bool BookExists(int id)
        {
            return _context.Books.Any(e => e.Id == id);
        }

        private async Task<string?> SaveImageAsync(IFormFile imageFile)
        {
            try
            {
                // Kiểm tra định dạng file
                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
                var fileExtension = Path.GetExtension(imageFile.FileName).ToLowerInvariant();
                
                if (!allowedExtensions.Contains(fileExtension))
                {
                    ModelState.AddModelError("imageFile", "Chỉ chấp nhận file ảnh: JPG, JPEG, PNG, GIF, WEBP");
                    return null;
                }

                // Kiểm tra kích thước file (tối đa 5MB)
                if (imageFile.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError("imageFile", "Kích thước file không được vượt quá 5MB");
                    return null;
                }

                // Tạo tên file duy nhất
                var fileName = $"{Guid.NewGuid()}{fileExtension}";
                var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads", "books");
                
                // Tạo thư mục nếu chưa tồn tại
                if (!Directory.Exists(uploadsFolder))
                {
                    Directory.CreateDirectory(uploadsFolder);
                }

                var filePath = Path.Combine(uploadsFolder, fileName);

                // Lưu file
                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await imageFile.CopyToAsync(fileStream);
                }

                // Trả về đường dẫn URL
                return $"/uploads/books/{fileName}";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving image file.");
                ModelState.AddModelError("imageFile", "Đã xảy ra lỗi khi lưu ảnh.");
                return null;
            }
        }

        private void DeleteImage(string imageUrl)
        {
            try
            {
                if (string.IsNullOrEmpty(imageUrl) || !imageUrl.StartsWith("/uploads/books/"))
                {
                    return; // Không xóa nếu là URL bên ngoài
                }

                var fileName = Path.GetFileName(imageUrl);
                var filePath = Path.Combine(_environment.WebRootPath, "uploads", "books", fileName);

                if (System.IO.File.Exists(filePath))
                {
                    System.IO.File.Delete(filePath);
                    _logger.LogInformation("Deleted image file: {FilePath}", filePath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting image file: {ImageUrl}", imageUrl);
            }
        }
    }
}

