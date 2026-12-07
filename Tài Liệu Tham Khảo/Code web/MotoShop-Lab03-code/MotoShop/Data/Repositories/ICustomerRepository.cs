using System.Collections.Generic;
using MotoShop.Models.Entities;

namespace MotoShop.Data.Repositories
{
    public interface ICustomerRepository
    {
        List<Customer> GetAll();
        Customer? GetById(int id);
        void Add(Customer customer);            // gives the customer a new Id
    }
}
