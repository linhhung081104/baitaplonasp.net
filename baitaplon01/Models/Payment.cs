using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace baitaplon01.Models
{
    public class Payment
    {
        public int Id { get; set; }

        [Display(Name = "Mã giao dịch PayOS")]
        [StringLength(100)]
        public string? PayOSCode { get; set; }

        [Display(Name = "Mã tham chiếu")]
        [StringLength(100)]
        public string? ReferenceId { get; set; }

        [Display(Name = "Loại thanh toán")]
        [Required]
        [StringLength(50)]
        public string PaymentType { get; set; } = string.Empty; // "LoanFee" hoặc "Fine"

        [Display(Name = "ID Phiếu mượn")]
        public int? LoanId { get; set; }

        [Display(Name = "Số tiền")]
        [Column(TypeName = "decimal(18,2)")]
        [Required]
        public decimal Amount { get; set; }

        [Display(Name = "Mô tả")]
        [StringLength(500)]
        public string? Description { get; set; }

        [Display(Name = "Trạng thái")]
        [StringLength(50)]
        public string Status { get; set; } = "Pending"; // Pending, Paid, Failed, Cancelled

        [Display(Name = "Link thanh toán")]
        [StringLength(500)]
        public string? PaymentLink { get; set; }

        [Display(Name = "Thông tin từ PayOS")]
        [Column(TypeName = "nvarchar(max)")]
        public string? PayOSResponse { get; set; }

        [Display(Name = "Ngày tạo")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [Display(Name = "Ngày cập nhật")]
        public DateTime? UpdatedAt { get; set; }

        [Display(Name = "Người tạo")]
        [StringLength(100)]
        public string? CreatedBy { get; set; }

        // Navigation properties
        [ForeignKey("LoanId")]
        public virtual Loan? Loan { get; set; }
    }
}

