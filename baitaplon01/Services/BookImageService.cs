using System.Text.Json;

namespace baitaplon01.Services
{
    public class BookImageService
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<BookImageService> _logger;

        public BookImageService(HttpClient httpClient, ILogger<BookImageService> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
            _httpClient.Timeout = TimeSpan.FromSeconds(10);
        }

        /// <summary>
        /// Tìm ảnh bìa sách từ Google Books API dựa trên ISBN
        /// </summary>
        public async Task<string?> GetBookImageUrlByISBNAsync(string? isbn)
        {
            if (string.IsNullOrWhiteSpace(isbn))
                return null;

            try
            {
                // Loại bỏ dấu gạch ngang và khoảng trắng
                var cleanISBN = isbn.Replace("-", "").Replace(" ", "");
                
                var url = $"https://www.googleapis.com/books/v1/volumes?q=isbn:{cleanISBN}";
                var response = await _httpClient.GetAsync(url);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    var jsonDoc = JsonDocument.Parse(content);
                    
                    if (jsonDoc.RootElement.TryGetProperty("items", out var items) && items.GetArrayLength() > 0)
                    {
                        var firstItem = items[0];
                        if (firstItem.TryGetProperty("volumeInfo", out var volumeInfo))
                        {
                            // Thử lấy ảnh lớn nhất có thể
                            if (volumeInfo.TryGetProperty("imageLinks", out var imageLinks))
                            {
                                // Ưu tiên: large > medium > small > thumbnail
                                if (imageLinks.TryGetProperty("large", out var large))
                                    return large.GetString();
                                if (imageLinks.TryGetProperty("medium", out var medium))
                                    return medium.GetString();
                                if (imageLinks.TryGetProperty("small", out var small))
                                    return small.GetString();
                                if (imageLinks.TryGetProperty("thumbnail", out var thumbnail))
                                    return thumbnail.GetString();
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error fetching image for ISBN {ISBN}", isbn);
            }

            return null;
        }

        /// <summary>
        /// Tìm ảnh bìa sách từ Google Books API dựa trên tên sách
        /// </summary>
        public async Task<string?> GetBookImageUrlByTitleAsync(string title, string? author = null)
        {
            if (string.IsNullOrWhiteSpace(title))
                return null;

            try
            {
                // Tạo query tìm kiếm
                var query = $"intitle:{title}";
                if (!string.IsNullOrWhiteSpace(author))
                {
                    query += $"+inauthor:{author}";
                }

                var url = $"https://www.googleapis.com/books/v1/volumes?q={Uri.EscapeDataString(query)}&maxResults=1";
                var response = await _httpClient.GetAsync(url);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    var jsonDoc = JsonDocument.Parse(content);
                    
                    if (jsonDoc.RootElement.TryGetProperty("items", out var items) && items.GetArrayLength() > 0)
                    {
                        var firstItem = items[0];
                        if (firstItem.TryGetProperty("volumeInfo", out var volumeInfo))
                        {
                            // Thử lấy ảnh lớn nhất có thể
                            if (volumeInfo.TryGetProperty("imageLinks", out var imageLinks))
                            {
                                // Ưu tiên: large > medium > small > thumbnail
                                if (imageLinks.TryGetProperty("large", out var large))
                                    return large.GetString();
                                if (imageLinks.TryGetProperty("medium", out var medium))
                                    return medium.GetString();
                                if (imageLinks.TryGetProperty("small", out var small))
                                    return small.GetString();
                                if (imageLinks.TryGetProperty("thumbnail", out var thumbnail))
                                    return thumbnail.GetString();
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error fetching image for title {Title}", title);
            }

            return null;
        }

        /// <summary>
        /// Tìm ảnh bìa sách - thử ISBN trước, nếu không có thì thử tên sách
        /// </summary>
        public async Task<string?> GetBookImageUrlAsync(string? isbn, string title, string? author = null)
        {
            // Thử tìm bằng ISBN trước (chính xác hơn)
            if (!string.IsNullOrWhiteSpace(isbn))
            {
                var imageUrl = await GetBookImageUrlByISBNAsync(isbn);
                if (!string.IsNullOrEmpty(imageUrl))
                    return imageUrl;
            }

            // Nếu không tìm được bằng ISBN, thử tìm bằng tên sách
            return await GetBookImageUrlByTitleAsync(title, author);
        }
    }
}

