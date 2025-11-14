using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using baitaplon01.Data;
using baitaplon01.Models;

namespace baitaplon01.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Librarian")]
    public class CategoriesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<CategoriesController> _logger;

        public CategoriesController(ApplicationDbContext context, ILogger<CategoriesController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: Admin/Categories
        public async Task<IActionResult> Index(string searchString)
        {
            var categories = from c in _context.Categories select c;

            if (!string.IsNullOrEmpty(searchString))
            {
                categories = categories.Where(c => c.Name.Contains(searchString) 
                    || (c.Description != null && c.Description.Contains(searchString)));
            }

            return View(await categories.OrderBy(c => c.Name).ToListAsync());
        }

        // GET: Admin/Categories/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var category = await _context.Categories
                .Include(c => c.Books)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (category == null)
            {
                return NotFound();
            }

            return View(category);
        }

        // GET: Admin/Categories/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Admin/Categories/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Description")] Category category)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    category.CreatedAt = DateTime.Now;
                    _context.Add(category);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Category {CategoryName} created successfully.", category.Name);
                    TempData["SuccessMessage"] = "Thêm thể loại thành công!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error creating category {CategoryName}.", category.Name);
                    ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi thêm thể loại.");
                }
            }
            return View(category);
        }

        // GET: Admin/Categories/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }
            return View(category);
        }

        // POST: Admin/Categories/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description,CreatedAt")] Category category)
        {
            if (id != category.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    category.UpdatedAt = DateTime.Now;
                    _context.Update(category);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Category {CategoryId} updated successfully.", id);
                    TempData["SuccessMessage"] = "Cập nhật thể loại thành công!";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException ex)
                {
                    if (!CategoryExists(category.Id))
                    {
                        return NotFound();
                    }
                    _logger.LogError(ex, "Concurrency error updating category {CategoryId}.", id);
                    ModelState.AddModelError(string.Empty, "Dữ liệu đã bị thay đổi. Vui lòng thử lại.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error updating category {CategoryId}.", id);
                    ModelState.AddModelError(string.Empty, "Đã xảy ra lỗi khi cập nhật thể loại.");
                }
            }
            return View(category);
        }

        // GET: Admin/Categories/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var category = await _context.Categories
                .Include(c => c.Books)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (category == null)
            {
                return NotFound();
            }

            if (category.Books.Any())
            {
                TempData["ErrorMessage"] = "Không thể xóa thể loại này vì đang có sách liên quan.";
                return RedirectToAction(nameof(Index));
            }

            return View(category);
        }

        // POST: Admin/Categories/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var category = await _context.Categories.FindAsync(id);
                if (category != null)
                {
                    _context.Categories.Remove(category);
                    await _context.SaveChangesAsync();
                    _logger.LogInformation("Category {CategoryId} deleted successfully.", id);
                    TempData["SuccessMessage"] = "Xóa thể loại thành công!";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting category {CategoryId}.", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi xóa thể loại.";
            }

            return RedirectToAction(nameof(Index));
        }

        private bool CategoryExists(int id)
        {
            return _context.Categories.Any(e => e.Id == id);
        }
    }
}

