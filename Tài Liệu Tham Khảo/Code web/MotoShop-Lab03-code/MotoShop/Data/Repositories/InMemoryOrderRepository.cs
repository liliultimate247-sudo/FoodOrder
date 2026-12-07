using System.Collections.Generic;
using System.Linq;
using MotoShop.Models.Entities;

namespace MotoShop.Data.Repositories
{
    public class InMemoryOrderRepository : IOrderRepository
    {
        private readonly object _lock = new object();

        public List<Order> GetAll()
        {
            return SeedData.Orders;
        }

        public Order? GetById(int id)
        {
            return SeedData.Orders.FirstOrDefault(o => o.Id == id);
        }

        public int NextId()
        {
            lock (_lock)
            {
                if (SeedData.Orders.Count == 0)
                {
                    return 1;
                }
                return SeedData.Orders.Max(o => o.Id) + 1;
            }
        }

        public void Add(Order order)
        {
            lock (_lock)
            {
                SeedData.Orders.Add(order);
            }
        }
    }
}
