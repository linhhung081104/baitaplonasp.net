using System.Text;
using System.Text.Json;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace baitaplon01.Services
{
    public class PayOSService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<PayOSService> _logger;
        private readonly string _clientId;
        private readonly string _apiKey;
        private readonly string _checksumKey;
        private readonly string _baseUrl;

        public PayOSService(HttpClient httpClient, IConfiguration configuration, ILogger<PayOSService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;

            _clientId = _configuration["PayOS:ClientId"] ?? throw new InvalidOperationException("PayOS:ClientId is not configured");
            _apiKey = _configuration["PayOS:ApiKey"] ?? throw new InvalidOperationException("PayOS:ApiKey is not configured");
            _checksumKey = _configuration["PayOS:ChecksumKey"] ?? throw new InvalidOperationException("PayOS:ChecksumKey is not configured");
            // PayOS API base URL - endpoint chính xác theo tài liệu PayOS
            // Endpoint đúng: https://api-merchant.payos.vn
            _baseUrl = _configuration["PayOS:BaseUrl"] ?? "https://api-merchant.payos.vn";
            
            // Log để debug
            _logger.LogInformation("PayOS Service initialized with BaseUrl: {BaseUrl}", _baseUrl);

            // Set authentication headers - PayOS yêu cầu x-client-id và x-api-key
            // Clear headers trước để tránh conflict nếu HttpClient được reuse
            if (_httpClient.DefaultRequestHeaders.Contains("x-client-id"))
            {
                _httpClient.DefaultRequestHeaders.Remove("x-client-id");
            }
            if (_httpClient.DefaultRequestHeaders.Contains("x-api-key"))
            {
                _httpClient.DefaultRequestHeaders.Remove("x-api-key");
            }
            if (_httpClient.DefaultRequestHeaders.Contains("x-api-version"))
            {
                _httpClient.DefaultRequestHeaders.Remove("x-api-version");
            }
            
            _httpClient.DefaultRequestHeaders.Add("x-client-id", _clientId);
            _httpClient.DefaultRequestHeaders.Add("x-api-key", _apiKey);
            _httpClient.DefaultRequestHeaders.Add("x-api-version", "2.1");
            
            _logger.LogInformation("PayOS Authentication configured - ClientId: {ClientId} (first 8 chars), ApiKey: {ApiKey} (first 8 chars)", 
                _clientId?.Substring(0, Math.Min(8, _clientId?.Length ?? 0)) ?? "N/A",
                _apiKey?.Substring(0, Math.Min(8, _apiKey?.Length ?? 0)) ?? "N/A");
        }

        public class CreatePaymentLinkRequest
        {
            public int orderCode { get; set; }
            public long amount { get; set; }
            public string description { get; set; } = string.Empty;
            public string cancelUrl { get; set; } = string.Empty;
            public string returnUrl { get; set; } = string.Empty;
            public List<Item>? items { get; set; }
            public string? signature { get; set; } // PayOS có thể yêu cầu signature
        }
        
        // Helper method để tính signature cho payment request
        // PayOS signature: HMAC SHA256 của chuỗi URL-encoded (theo file PHP đúng)
        // Format: amount={amount}&cancelUrl={cancelUrl}&description={description}&orderCode={orderCode}&returnUrl={returnUrl}
        // LƯU Ý: KHÔNG có items trong signature, thứ tự: amount, cancelUrl, description, orderCode, returnUrl
        private string CalculatePaymentRequestSignature(int orderCode, long amount, string description, string cancelUrl, string returnUrl)
        {
            try
            {
                // PayOS signature format: URL-encoded string (key=value&key=value)
                // Format chính xác theo PHP: amount={amount}&cancelUrl={cancelUrl}&description={description}&orderCode={orderCode}&returnUrl={returnUrl}
                // Thứ tự: amount, cancelUrl, description, orderCode, returnUrl
                var raw = $"amount={amount}&cancelUrl={cancelUrl}&description={description}&orderCode={orderCode}&returnUrl={returnUrl}";
                
                // Tính HMAC SHA256
                using var hmac = new System.Security.Cryptography.HMACSHA256(Encoding.UTF8.GetBytes(_checksumKey));
                var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(raw));
                var signature = BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
                
                _logger.LogInformation("PayOS Signature calculated - Raw: {Raw}, Signature: {Signature}", raw, signature);
                return signature;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calculating payment request signature");
                return string.Empty;
            }
        }

        public class Item
        {
            public string name { get; set; } = string.Empty;
            public int quantity { get; set; }
            public long price { get; set; }
        }

        public class CreatePaymentLinkResponse
        {
            // PayOS trả về code dưới dạng string (ví dụ: "00", "401")
            public string code { get; set; } = string.Empty;
            public string? desc { get; set; }
            public PaymentData? data { get; set; }
        }

        public class PaymentData
        {
            public string? bin { get; set; }
            public string? accountNumber { get; set; }
            public string? accountName { get; set; }
            public long amount { get; set; }
            public string? description { get; set; }
            public int orderCode { get; set; }
            public string? currency { get; set; }
            public string? paymentLinkId { get; set; }
            public string? qrCode { get; set; }
            public string? checkoutUrl { get; set; }
        }

        public class WebhookData
        {
            public string code { get; set; } = string.Empty;
            public string desc { get; set; } = string.Empty;
            public WebhookPaymentData? data { get; set; }
        }

        public class WebhookPaymentData
        {
            public int orderCode { get; set; }
            public long amount { get; set; }
            public string? description { get; set; }
            public string? accountNumber { get; set; }
            public string? reference { get; set; }
            public string? transactionDateTime { get; set; }
            public string? currency { get; set; }
            public string? paymentLinkId { get; set; }
            public string? code { get; set; }
            public string? desc { get; set; }
            public int counterAccountBankId { get; set; }
            public string? counterAccountBankName { get; set; }
            public string? counterAccountName { get; set; }
            public string? counterAccountNumber { get; set; }
            public string? virtualAccountName { get; set; }
            public string? virtualAccountNumber { get; set; }
        }

        public async Task<CreatePaymentLinkResponse> CreatePaymentLinkAsync(
            int orderCode,
            long amount,
            string description,
            string cancelUrl,
            string returnUrl,
            List<Item>? items = null)
        {
            try
            {
                // Validation
                if (orderCode <= 0)
                {
                    throw new ArgumentException("orderCode must be a positive integer", nameof(orderCode));
                }
                
                if (amount <= 0)
                {
                    throw new ArgumentException("amount must be greater than 0", nameof(amount));
                }
                
                if (string.IsNullOrWhiteSpace(description))
                {
                    throw new ArgumentException("description is required", nameof(description));
                }
                
                // Trim description trước khi xử lý (theo PHP)
                description = description.Trim();
                
                // Giới hạn độ dài description (theo PHP code: 25 ký tự)
                if (description.Length > 25)
                {
                    description = description.Substring(0, 25);
                    _logger.LogWarning("Description truncated to 25 characters (PayOS limit)");
                }
                
                if (string.IsNullOrWhiteSpace(cancelUrl))
                {
                    throw new ArgumentException("cancelUrl is required", nameof(cancelUrl));
                }
                
                if (string.IsNullOrWhiteSpace(returnUrl))
                {
                    throw new ArgumentException("returnUrl is required", nameof(returnUrl));
                }
                
                // Validate items nếu có
                if (items != null && items.Any())
                {
                    foreach (var item in items)
                    {
                        if (string.IsNullOrWhiteSpace(item.name))
                        {
                            throw new ArgumentException("Item name is required", nameof(items));
                        }
                        if (item.quantity <= 0)
                        {
                            throw new ArgumentException("Item quantity must be greater than 0", nameof(items));
                        }
                        if (item.price <= 0)
                        {
                            throw new ArgumentException("Item price must be greater than 0", nameof(items));
                        }
                    }
                }
                
                // PayOS có thể yêu cầu items - nếu null hoặc empty, tạo item mặc định từ description và amount
                List<Item> finalItems;
                if (items == null || !items.Any())
                {
                    // Tạo item mặc định nếu không có items
                    finalItems = new List<Item>
                    {
                        new Item
                        {
                            name = description.Trim().Length > 100 ? description.Trim().Substring(0, 100) : description.Trim(),
                            quantity = 1,
                            price = amount
                        }
                    };
                    _logger.LogInformation("No items provided, creating default item from description and amount");
                }
                else
                {
                    finalItems = items;
                }
                
                // Tính signature cho request (theo format PHP đúng)
                // Format: amount={amount}&cancelUrl={cancelUrl}&description={description}&orderCode={orderCode}&returnUrl={returnUrl}
                // LƯU Ý: KHÔNG có items trong signature
                var signature = CalculatePaymentRequestSignature(
                    orderCode, 
                    amount, 
                    description.Trim(), 
                    cancelUrl.Trim(), 
                    returnUrl.Trim()
                );
                
                // Kiểm tra xem có cần gửi signature không (theo PHP họ luôn gửi signature)
                var includeSignature = _configuration.GetValue<bool>("PayOS:IncludeSignature", true);
                
                _logger.LogInformation("PayOS Request - IncludeSignature: {IncludeSignature}, Signature: {Signature}", 
                    includeSignature, includeSignature ? signature : "Not included");

                // PayOS yêu cầu property names giữ nguyên như trong class (camelCase)
                // Theo PHP code: KHÔNG có items trong request body, chỉ có: orderCode, amount, description, returnUrl, cancelUrl, signature
                // Nhưng để an toàn, tôi sẽ thử cả 2 cách: có items và không có items
                var includeItems = _configuration.GetValue<bool>("PayOS:IncludeItems", false); // Mặc định false theo PHP
                
                var jsonOptions = new JsonSerializerOptions
                {
                    WriteIndented = false,
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                };
                
                // Tạo request object theo format PHP (không có items)
                object jsonObject;
                if (includeSignature && !string.IsNullOrEmpty(signature))
                {
                    if (includeItems)
                    {
                        // Có items (thử nếu PayOS yêu cầu)
                        jsonObject = new
                        {
                            orderCode = orderCode,
                            amount = amount,
                            description = description.Trim(),
                            cancelUrl = cancelUrl.Trim(),
                            returnUrl = returnUrl.Trim(),
                            items = finalItems,
                            signature = signature
                        };
                    }
                    else
                    {
                        // Không có items (theo PHP code đúng)
                        jsonObject = new
                        {
                            orderCode = orderCode,
                            amount = amount,
                            description = description.Trim(),
                            cancelUrl = cancelUrl.Trim(),
                            returnUrl = returnUrl.Trim(),
                            signature = signature
                        };
                    }
                }
                else
                {
                    // Không có signature (không nên xảy ra, nhưng để an toàn)
                    if (includeItems)
                    {
                        jsonObject = new
                        {
                            orderCode = orderCode,
                            amount = amount,
                            description = description.Trim(),
                            cancelUrl = cancelUrl.Trim(),
                            returnUrl = returnUrl.Trim(),
                            items = finalItems
                        };
                    }
                    else
                    {
                        jsonObject = new
                        {
                            orderCode = orderCode,
                            amount = amount,
                            description = description.Trim(),
                            cancelUrl = cancelUrl.Trim(),
                            returnUrl = returnUrl.Trim()
                        };
                    }
                }
                
                var json = JsonSerializer.Serialize(jsonObject, jsonOptions);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                _logger.LogInformation("PayOS CreatePaymentLink Request URL: {Url}", $"{_baseUrl}/v2/payment-requests");
                _logger.LogInformation("PayOS CreatePaymentLink Request Body: {Body}", json);
                _logger.LogInformation("PayOS Request Details - OrderCode: {OrderCode}, Amount: {Amount}, Description: {Description}", 
                    orderCode, amount, description);
                _logger.LogInformation("PayOS URLs - CancelUrl: {CancelUrl}, ReturnUrl: {ReturnUrl}", cancelUrl, returnUrl);
                _logger.LogInformation("PayOS Items Count: {Count}", items?.Count ?? 0);
                _logger.LogInformation("PayOS Configuration - ClientId: {ClientId}, BaseUrl: {BaseUrl}", 
                    _clientId?.Substring(0, Math.Min(8, _clientId?.Length ?? 0)) + "...", _baseUrl);

                HttpResponseMessage response;
                string responseContent;
                
                try
                {
                    // PayOS API endpoint - thử v2 trước, nếu lỗi có thể cần v1
                    var apiEndpoint = $"{_baseUrl}/v2/payment-requests";
                    _logger.LogInformation("Calling PayOS API endpoint: {Endpoint}", apiEndpoint);
                    
                    response = await _httpClient.PostAsync(apiEndpoint, content);
                    responseContent = await response.Content.ReadAsStringAsync();
                }
                catch (System.Net.Http.HttpRequestException httpEx)
                {
                    _logger.LogError(httpEx, "Network error when calling PayOS API: {Message}", httpEx.Message);
                    
                    // Kiểm tra lỗi DNS cụ thể
                    var errorMsg = httpEx.Message?.ToLower() ?? "";
                    var innerMsg = httpEx.InnerException?.Message?.ToLower() ?? "";
                    
                    if (errorMsg.Contains("could not be resolved") || 
                        errorMsg.Contains("no such host") ||
                        errorMsg.Contains("name or service not known") ||
                        errorMsg.Contains("tên miền") ||
                        errorMsg.Contains("no data of the requested type") ||
                        innerMsg.Contains("could not be resolved") ||
                        innerMsg.Contains("no such host") ||
                        innerMsg.Contains("name or service not known") ||
                        innerMsg.Contains("no data of the requested type"))
                    {
                        throw new Exception(
                            "Không thể kết nối đến PayOS API. Lỗi DNS: Không tìm thấy tên miền.\n\n" +
                            "Vui lòng kiểm tra:\n" +
                            "1. Kết nối internet\n" +
                            "2. DNS settings (thử đổi sang Google DNS: 8.8.8.8)\n" +
                            "3. Firewall/Proxy có chặn không\n" +
                            "4. Kiểm tra PayOS Dashboard để xác nhận API endpoint chính xác\n" +
                            "5. Thử ping api.payos.vn trong Command Prompt\n" +
                            "6. Liên hệ PayOS support nếu vẫn không được\n\n" +
                            "Xem hướng dẫn chi tiết trong file: PAYOS_DNS_FIX_GUIDE.md", httpEx);
                    }
                    
                    throw new Exception($"Lỗi kết nối đến PayOS: {httpEx.Message}. Vui lòng kiểm tra kết nối internet và thử lại.", httpEx);
                }
                catch (System.Threading.Tasks.TaskCanceledException timeoutEx)
                {
                    _logger.LogError(timeoutEx, "Timeout when calling PayOS API");
                    throw new Exception("Kết nối đến PayOS bị timeout. Vui lòng thử lại sau.", timeoutEx);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Unexpected error when calling PayOS API: {Message}", ex.Message);
                    throw new Exception($"Lỗi không xác định khi gọi PayOS API: {ex.Message}", ex);
                }

                _logger.LogInformation("PayOS CreatePaymentLink Response Status: {StatusCode}", response.StatusCode);
                _logger.LogInformation("PayOS CreatePaymentLink Response: {Response}", responseContent);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("PayOS API Error: {StatusCode} - {Content}", response.StatusCode, responseContent);
                    
                    // Xử lý lỗi 401 Unauthorized cụ thể
                    if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    {
                        var errorMessage = "PayOS API Error: Unauthorized (401)\n\n";
                        errorMessage += "Nguyên nhân: API Key hoặc Client Key không hợp lệ hoặc không tìm thấy.\n\n";
                        errorMessage += "Vui lòng kiểm tra:\n";
                        errorMessage += "1. Đăng nhập vào https://my.payos.vn/\n";
                        errorMessage += "2. Vào phần 'API Access' hoặc 'API Keys'\n";
                        errorMessage += "3. Lấy lại ClientId và ApiKey chính xác\n";
                        errorMessage += "4. Cập nhật trong appsettings.json:\n";
                        errorMessage += "   - PayOS:ClientId\n";
                        errorMessage += "   - PayOS:ApiKey\n";
                        errorMessage += "5. Đảm bảo không có khoảng trắng thừa trong keys\n";
                        errorMessage += "6. Restart ứng dụng sau khi cập nhật\n\n";
                        errorMessage += $"Chi tiết lỗi: {responseContent}";
                        
                        throw new Exception(errorMessage);
                    }
                    
                    throw new Exception($"PayOS API Error: {response.StatusCode} - {responseContent}");
                }

                var result = JsonSerializer.Deserialize<CreatePaymentLinkResponse>(responseContent, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (result == null)
                {
                    _logger.LogError("Failed to deserialize PayOS response: {Response}", responseContent);
                    throw new Exception("Failed to deserialize PayOS response");
                }

                // Kiểm tra response code từ PayOS
                // PayOS trả về code dưới dạng string: "00" = success, các mã khác = error
                if (result.code != "00" && result.code != "200")
                {
                    _logger.LogError("PayOS returned error code: {Code}, Description: {Desc}", result.code, result.desc);
                    _logger.LogError("PayOS Request that caused error - URL: {Url}, Body: {Body}", 
                        $"{_baseUrl}/v2/payment-requests", json);
                    
                    // Xử lý lỗi Code 201 - Signature không hợp lệ
                    if (result.code == "201")
                    {
                        var errorMessage = "PayOS Error: Code 201 - Mã kiểm tra (signature) không hợp lệ.\n\n";
                        errorMessage += "Nguyên nhân: Signature trong request body không đúng format hoặc PayOS không yêu cầu signature.\n\n";
                        errorMessage += "Giải pháp:\n";
                        errorMessage += "1. Thử bỏ signature: Đặt 'PayOS:IncludeSignature' = false trong appsettings.json\n";
                        errorMessage += "2. Kiểm tra ChecksumKey có đúng không\n";
                        errorMessage += "3. Kiểm tra format signature trong logs\n";
                        errorMessage += "4. Liên hệ PayOS support để xác nhận format signature chính xác\n\n";
                        errorMessage += $"Request body đã được log để debug.";
                        
                        throw new Exception(errorMessage);
                    }
                    
                    throw new Exception($"PayOS Error: Code {result.code} - {result.desc ?? "Unknown error"}. " +
                        $"Request body đã được log để debug.");
                }

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating PayOS payment link");
                throw;
            }
        }

        public bool VerifyWebhookSignature(string webhookData, string signature)
        {
            try
            {
                using var hmac = new System.Security.Cryptography.HMACSHA256(Encoding.UTF8.GetBytes(_checksumKey));
                var computedHash = hmac.ComputeHash(Encoding.UTF8.GetBytes(webhookData));
                var computedSignature = BitConverter.ToString(computedHash).Replace("-", "").ToLower();

                return computedSignature == signature.ToLower();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying webhook signature");
                return false;
            }
        }

        public async Task<WebhookData?> GetPaymentInfoAsync(int orderCode)
        {
            try
            {
                var response = await _httpClient.GetAsync($"{_baseUrl}/v2/payment-requests/{orderCode}");
                var responseContent = await response.Content.ReadAsStringAsync();

                _logger.LogInformation("PayOS GetPaymentInfo Response: {Response}", responseContent);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("PayOS API Error: {StatusCode} - {Content}", response.StatusCode, responseContent);
                    return null;
                }

                var result = JsonSerializer.Deserialize<WebhookData>(responseContent, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting PayOS payment info");
                return null;
            }
        }
    }
}

