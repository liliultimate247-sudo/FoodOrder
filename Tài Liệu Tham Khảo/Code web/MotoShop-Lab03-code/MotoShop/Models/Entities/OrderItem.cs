using System.ComponentModel.DataAnnotations;

namespace MotoShop.Models.Entities
{
    // One line of an order; it belongs to the Order aggregate
    public class OrderItem
    {
        // internal: only code in this project (in practice, Order) can create an item
        internal OrderItem(Motorbike motorbike, int quantity)
        {
            Motorbike = motorbike;
            MotorbikeId = motorbike.Id;

            // Price snapshot: later price changes must not change this order
            UnitPrice = motorbike.SalePrice;
            Quantity = quantity;
        }

        // Get-only properties: set once in the constructor, never changed
        public int MotorbikeId { get; }
        public Motorbike Motorbike { get; }

        [Display(Name = "Unit price")]
        [DisplayFormat(DataFormatString = "{0:N0} VND")]
        public decimal UnitPrice { get; }

        [Display(Name = "Quantity")]
        public int Quantity { get; private set; }

        [Display(Name = "Line total")]
        [DisplayFormat(DataFormatString = "{0:N0} VND")]
        public decimal LineTotal
        {
            get { return UnitPrice * Quantity; }
        }

        // Called by Order when the same motorbike is added again
        internal void Increase(int quantity)
        {
            Quantity += quantity;
        }
    }
}
