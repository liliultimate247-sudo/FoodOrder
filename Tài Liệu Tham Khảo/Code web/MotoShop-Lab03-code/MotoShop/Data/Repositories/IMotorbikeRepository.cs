using System.Collections.Generic;
using MotoShop.Models.Entities;

namespace MotoShop.Data.Repositories
{
    // The controller depends on this interface, not on where the data is stored
    public interface IMotorbikeRepository
    {
        List<Motorbike> GetAll();
        Motorbike? GetById(int id);             // null when the id does not exist
        List<Brand> GetBrands();
        Brand? GetBrandByCode(string code);
    }
}
