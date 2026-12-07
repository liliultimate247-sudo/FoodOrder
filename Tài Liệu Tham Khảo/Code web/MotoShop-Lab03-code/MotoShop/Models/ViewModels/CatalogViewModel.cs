using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc.Rendering;
using MotoShop.Models.Entities;
using MotoShop.Models.Inputs;

namespace MotoShop.Models.ViewModels
{
    // The result of one catalog request: the filter used, one page of items,
    // and the options of the two drop-down lists (prepared by the controller)
    public class CatalogViewModel
    {
        public MotorbikeFilter Filter { get; set; } = new MotorbikeFilter();
        public List<Motorbike> Items { get; set; } = new List<Motorbike>();
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public SelectList? BrandOptions { get; set; }
        public SelectList? SortOptions { get; set; }
    }
}
