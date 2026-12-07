using Microsoft.AspNetCore.Mvc;
using MotoShop.Data;

namespace MotoShop.Controllers
{
    public class CategoryController : Controller
    {
        // GET /Category
        public ActionResult Index()
        {
            return View(SeedData.Categories);
        }
    }
}
