using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using MotoShop.Models.Enums;

namespace MotoShop.Models.Entities
{
    // Aggregate root: the order and its lines are changed only through this class
    public class Order
    {
        // Private list: code outside the class cannot add or remove lines directly
        private readonly List<OrderItem> _items = new List<OrderItem>();

        public Order(int id, Customer customer, DateTime orderDate)
        {
            if (customer == null)                   // an order needs a customer
            {
                throw new ArgumentNullException(nameof(customer));
            }
            Id = id;
            Customer = customer;
            OrderDate = orderDate;
            Status = OrderStatus.Pending;           // every new order starts as Pending
        }

        public int Id { get; }
        public Customer Customer { get; }

        [Display(Name = "Order date")]
        [DisplayFormat(DataFormatString = "{0:dd/MM/yyyy HH:mm}")]
        public DateTime OrderDate { get; }

        [Display(Name = "Status")]
        public OrderStatus Status { get; private set; }

        // Read-only view of the lines: callers can read them but not modify the list
        public IReadOnlyList<OrderItem> Items
        {
            get { return _items.AsReadOnly(); }
        }

        [Display(Name = "Total")]
        [DisplayFormat(DataFormatString = "{0:N0} VND")]
        public decimal Total
        {
            get { return _items.Sum(i => i.LineTotal); }
        }

        [Display(Name = "Units")]
        public int TotalQuantity
        {
            get { return _items.Sum(i => i.Quantity); }
        }

        public void AddItem(Motorbike motorbike, int quantity = 1)
        {
            if (motorbike == null)
            {
                throw new ArgumentNullException(nameof(motorbike));
            }
            EnsureStatus(OrderStatus.Pending, "add items to");
            if (quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(quantity), quantity,
                    "Quantity must be positive.");
            }

            // The same motorbike twice -> one line with a larger quantity
            OrderItem? existing = _items.FirstOrDefault(
                i => i.MotorbikeId == motorbike.Id);
            int requested = quantity + (existing != null ? existing.Quantity : 0);
            if (requested > motorbike.StockQuantity)
            {
                throw new InvalidOperationException(
                    $"Only {motorbike.StockQuantity} unit(s) of " +
                    $"{motorbike.Name} left.");
            }

            if (existing == null)
            {
                _items.Add(new OrderItem(motorbike, quantity));
            }
            else
            {
                existing.Increase(quantity);
            }
        }

        public void Confirm()
        {
            EnsureStatus(OrderStatus.Pending, "confirm");
            if (_items.Count == 0)
            {
                throw new InvalidOperationException(
                    "An empty order cannot be confirmed.");
            }

            // Check every line first, so that the stock is never changed only partly
            OrderItem? shortage = _items.FirstOrDefault(
                i => i.Quantity > i.Motorbike.StockQuantity);
            if (shortage != null)
            {
                throw new InvalidOperationException(
                    $"Not enough stock for {shortage.Motorbike.Name}.");
            }

            // All lines are valid: now reduce the stock and change the status
            foreach (OrderItem item in _items)
            {
                item.Motorbike.Sell(item.Quantity);
            }
            Status = OrderStatus.Confirmed;
        }

        public void MarkDelivered()
        {
            EnsureStatus(OrderStatus.Confirmed, "deliver");
            Status = OrderStatus.Delivered;
        }

        public void Cancel()
        {
            if (Status == OrderStatus.Delivered || Status == OrderStatus.Cancelled)
            {
                throw new InvalidOperationException(
                    $"An order that is {StatusText()} cannot be cancelled.");
            }

            // A confirmed order has already taken units from stock: give them back
            if (Status == OrderStatus.Confirmed)
            {
                foreach (OrderItem item in _items)
                {
                    item.Motorbike.Restock(item.Quantity);
                }
            }
            Status = OrderStatus.Cancelled;
        }

        // Shared guard: an action is allowed only in the expected status
        private void EnsureStatus(OrderStatus expected, string action)
        {
            if (Status != expected)
            {
                throw new InvalidOperationException(
                    $"Cannot {action} an order that is {StatusText()}.");
            }
        }

        private string StatusText()
        {
            return Status.GetDisplayName().ToLower();
        }
    }
}
