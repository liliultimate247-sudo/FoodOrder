using System.Collections.Generic;
using System.Linq;
using MotoShop.Models.Entities;

namespace MotoShop.Data.Repositories
{
    public class InMemoryCustomerRepository : ICustomerRepository
    {
        // One shared instance serves all requests, so changes are made under a lock
        private readonly object _lock = new object();

        public List<Customer> GetAll()
        {
            return SeedData.Customers;
        }

        public Customer? GetById(int id)
        {
            return SeedData.Customers.FirstOrDefault(c => c.Id == id);
        }

        public void Add(Customer customer)
        {
            lock (_lock)
            {
                // Next Id = largest existing Id + 1
                int nextId = 1;
                if (SeedData.Customers.Count > 0)
                {
                    nextId = SeedData.Customers.Max(c => c.Id) + 1;
                }
                customer.Id = nextId;
                SeedData.Customers.Add(customer);
            }
        }
    }
}
