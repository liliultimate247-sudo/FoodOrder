using System;
using System.Collections.Generic;

namespace MotoShop.Models.Entities
{
    public class Brand
    {
        // Primary key: a property named Id is recognised as the key by convention
        public int Id { get; set; }

        // string.Empty as the default value, so the property is never null
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;

        // string? = optional value, may be null
        public string? Country { get; set; }

        public int FoundedYear { get; set; }

        // Default value: a new brand is active unless stated otherwise
        public bool IsActive { get; set; } = true;

        // Set automatically when the object is created
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Navigation property (added in Exercise 3): one brand has many motorbikes
        public List<Motorbike> Motorbikes { get; } = new List<Motorbike>();
    }
}
