using System.ComponentModel.DataAnnotations;

namespace MotoShop.Models.Enums
{
    // The life cycle of an order: Pending -> Confirmed -> Delivered, or Cancelled
    public enum OrderStatus
    {
        [Display(Name = "Pending")]   Pending,
        [Display(Name = "Confirmed")] Confirmed,
        [Display(Name = "Delivered")] Delivered,
        [Display(Name = "Cancelled")] Cancelled
    }
}
