using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WedNightFury.Models
{
    [Table("momo_order_drafts")]
    public class MoMoOrderDraft
    {
        [Key]
        public int Id { get; set; }

        // ai tạo draft
        public int CustomerId { get; set; }

        // trạng thái draft: CREATED | PAID | FAILED
        [MaxLength(20)]
        public string Status { get; set; } = "CREATED";

        // số tiền cần thanh toán (ship fee)
        [Column(TypeName = "decimal(18,0)")]
        public decimal Amount { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // dữ liệu order lưu tạm (json)
        public string PayloadJson { get; set; } = "";

        // sau khi paid thì gắn orderId
        public int? OrderId { get; set; }

        // momo trả về orderId dạng ORDER_{draftId}_...
        [MaxLength(100)]
        public string? MomoOrderId { get; set; }

        // message trả về của momo
        [MaxLength(500)]
        public string? MomoMessage { get; set; }

        public DateTime? PaidAt { get; set; }
    }
}
