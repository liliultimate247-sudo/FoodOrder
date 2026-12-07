using System.Collections.Generic;

namespace MotoShop.Models.ViewModels
{
    // Small classes for the rows of the report tables
    public class BrandRevenue
    {
        public string Brand { get; set; } = string.Empty;
        public int UnitsSold { get; set; }
        public decimal Revenue { get; set; }
    }

    public class BestSeller
    {
        public string Motorbike { get; set; } = string.Empty;
        public int UnitsSold { get; set; }
        public decimal Revenue { get; set; }
    }

    // A ViewModel: exactly the data the report view needs, already calculated
    public class SalesReportViewModel
    {
        public List<BrandRevenue> RevenueByBrand { get; set; }
            = new List<BrandRevenue>();
        public List<BestSeller> TopSellers { get; set; } = new List<BestSeller>();
        public Dictionary<string, int> OrdersByStatus { get; set; }
            = new Dictionary<string, int>();
        public decimal TotalRevenue { get; set; }
        public decimal AverageOrderValue { get; set; }
    }
}
