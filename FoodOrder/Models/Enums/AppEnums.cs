namespace FoodOrder.Models.Enums;

public enum OrderStatus
{
    Placed = 0,
    Accepted = 1,
    Preparing = 2,
    Delivering = 3,
    Delivered = 4,
    Cancelled = 5
}

public enum PaymentMethod
{
    CashOnDelivery = 0,
    OnlineSandbox = 1
}

public enum PaymentStatus
{
    Pending = 0,
    Paid = 1,
    Failed = 2,
    Refunded = 3
}

public enum RestaurantStatus
{
    PendingApproval = 0,
    Approved = 1,
    Suspended = 2
}

public enum VoucherDiscountType
{
    FixedAmount = 0,
    Percentage = 1
}
