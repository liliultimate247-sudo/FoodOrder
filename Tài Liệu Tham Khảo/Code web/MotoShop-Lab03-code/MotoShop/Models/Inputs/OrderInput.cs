using System.Collections.Generic;

namespace MotoShop.Models.Inputs
{
    // Input model for a new order: one customer and several lines
    public class OrderInput
    {
        public int CustomerId { get; set; }

        // Collection: bound from fields named Lines[0].MotorbikeId, Lines[1]...
        public List<OrderLineInput> Lines { get; set; } = new List<OrderLineInput>();
    }

    public class OrderLineInput
    {
        public int MotorbikeId { get; set; }        // 0 = this line is not used
        public int Quantity { get; set; } = 1;
    }
}
