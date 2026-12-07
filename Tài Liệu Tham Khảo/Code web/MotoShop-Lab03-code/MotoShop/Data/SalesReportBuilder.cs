using System;
using System.Collections.Generic;
using System.Linq;
using MotoShop.Models.Entities;
using MotoShop.Models.Enums;
using MotoShop.Models.ViewModels;

namespace MotoShop.Data
{
    public static class SalesReportBuilder
    {
        // Turns the orders (Model) into the numbers of the report (ViewModel)
        public static SalesReportViewModel Build(List<Order> orders)
        {
            // Only confirmed and delivered orders count as sales
            List<Order> completed = orders
                .Where(o => o.Status == OrderStatus.Confirmed
                         || o.Status == OrderStatus.Delivered)
                .ToList();

            // SelectMany: flatten the orders into one list of order lines
            List<OrderItem> lines = completed.SelectMany(o => o.Items).ToList();

            // One row per brand: units and revenue of its lines
            List<BrandRevenue> revenueByBrand = lines
                .GroupBy(i => i.Motorbike.Brand?.Name ?? "(unknown)")
                .Select(g => new BrandRevenue
                {
                    Brand = g.Key,
                    UnitsSold = g.Sum(i => i.Quantity),
                    Revenue = g.Sum(i => i.LineTotal)
                })
                .OrderByDescending(r => r.Revenue)
                .ToList();

            // Rank by units sold, then by revenue, and keep the first three
            List<BestSeller> topSellers = lines
                .GroupBy(i => i.Motorbike.Name)
                .Select(g => new BestSeller
                {
                    Motorbike = g.Key,
                    UnitsSold = g.Sum(i => i.Quantity),
                    Revenue = g.Sum(i => i.LineTotal)
                })
                .OrderByDescending(s => s.UnitsSold)
                .ThenByDescending(s => s.Revenue)
                .Take(3)
                .ToList();

            // All orders (not only completed ones), counted per status
            Dictionary<string, int> ordersByStatus = orders
                .GroupBy(o => o.Status)
                .OrderBy(g => g.Key)
                .ToDictionary(g => g.Key.GetDisplayName(), g => g.Count());

            var report = new SalesReportViewModel();
            report.RevenueByBrand = revenueByBrand;
            report.TopSellers = topSellers;
            report.OrdersByStatus = ordersByStatus;
            report.TotalRevenue = completed.Sum(o => o.Total);
            if (completed.Count > 0)
            {
                decimal average = completed.Average(o => o.Total);
                report.AverageOrderValue = Math.Round(average, 0);
            }
            return report;
        }
    }
}
