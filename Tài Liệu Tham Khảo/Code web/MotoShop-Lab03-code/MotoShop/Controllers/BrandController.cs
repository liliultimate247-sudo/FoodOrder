using Microsoft.AspNetCore.Mvc;
using MotoShop.Data;

namespace MotoShop.Controllers
{
    public class BrandController : Controller
    {
        // Thin controller: it only passes the Model to the view
        public ActionResult Index()
        {
            return View(SeedData.Brands);
        }
    }
}
