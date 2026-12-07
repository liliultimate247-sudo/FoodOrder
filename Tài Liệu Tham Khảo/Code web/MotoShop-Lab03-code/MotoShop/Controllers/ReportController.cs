using Microsoft.AspNetCore.Mvc;
using MotoShop.Data;
using MotoShop.Models.ViewModels;

namespace MotoShop.Controllers
{
    public class ReportController : Controller
    {
        // No calculation here: the builder turns the Model into a ViewModel
        public ActionResult Index()
        {
            SalesReportViewModel report = SalesReportBuilder.Build(SeedData.Orders);
            return View(report);
        }
    }
}
