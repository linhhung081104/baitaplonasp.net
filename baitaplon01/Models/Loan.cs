using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace baitaplon01.Models
{
    public class Loan
    {
        public int Id { get; set; }

        [Required]
        [Display(Name = "Thành viên")]
        public int MemberId { get; set; }

        [Required]
        [Display(Name = "Sách")]
        public int BookId { get; set; }

        [Required]
        [Display(Name = "Ngày mượn")]
        [DataType(DataType.Date)]
        public DateTime LoanDate { get; set; } = DateTime.Now;

        [Required]
        [Display(Name = "Ngày hẹn trả")]
        [DataType(DataType.Date)]
        public DateTime DueDate { get; set; }

        [Display(Name = "Ngày trả thực tế")]
        [DataType(DataType.Date)]
        public DateTime? ReturnDate { get; set; }

        [Display(Name = "Số lần gia hạn")]
        [Range(0, 3, ErrorMessage = "Chỉ được gia hạn tối đa 3 lần")]
        public int RenewalCount { get; set; } = 0;

        [Display(Name = "Tiền phạt")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal FineAmount { get; set; } = 0;

        [Display(Name = "Trạng thái")]
        [StringLength(20)]
        public string Status { get; set; } = "Borrowed"; // Borrowed, Returned, Overdue

        [Display(Name = "Ghi chú")]
        [StringLength(500)]
        public string? Notes { get; set; }

        [Display(Name = "Người xử lý")]
        public string? ProcessedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }

        // Navigation properties
        [ForeignKey("MemberId")]
        public virtual Member Member { get; set; } = null!;

        [ForeignKey("BookId")]
        public virtual Book Book { get; set; } = null!;
    }
}

