using System;
using System.Collections.Generic;
using System.Linq;
using MotoShop.Models.Entities;

namespace MotoShop.Data.Repositories
{
    // Reads the sample data of Lab 2; registered as a Singleton in Program.cs
    public class InMemoryMotorbikeRepository : IMotorbikeRepository
    {
        public List<Motorbike> GetAll()
        {
            return SeedData.Motorbikes;
        }

        public Motorbike? GetById(int id)
        {
            return SeedData.Motorbikes.FirstOrDefault(m => m.Id == id);
        }

        public List<Brand> GetBrands()
        {
            return SeedData.Brands;
        }

        // Codes are compared without case: "honda", "Honda" and "HONDA" all match
        public Brand? GetBrandByCode(string code)
        {
            return SeedData.Brands.FirstOrDefault(
                b => string.Equals(b.Code, code, StringComparison.OrdinalIgnoreCase));
        }
    }
}
