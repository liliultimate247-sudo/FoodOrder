using System.Collections.Generic;
using MotoShop.Models.Entities;

namespace MotoShop.Data.Repositories
{
    public interface IOrderRepository
    {
        List<Order> GetAll();
        Order? GetById(int id);
        int NextId();                           // Order.Id is set in its constructor
        void Add(Order order);
    }
}
