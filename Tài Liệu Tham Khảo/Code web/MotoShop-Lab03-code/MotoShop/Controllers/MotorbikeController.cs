using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using MotoShop.Data.Repositories;
using MotoShop.Models.Entities;

namespace MotoShop.Controllers
{
    public class MotorbikeController : Controller
    {
        private readonly IMotorbikeRepository _repository;

        // Constructor injection: DI passes the registered IMotorbikeRepository
        public MotorbikeController(IMotorbikeRepository repository)
        {
            _repository = repository;
        }

        // GET /Motorbike -> HTML page (ViewResult)
        public ActionResult Index()
        {
            return View(_repository.GetAll());
        }

        // GET /Motorbike/Details/3 -> HTML page, or 404 when the id does not exist
        public ActionResult Details(int id)
        {
            Motorbike? bike = _repository.GetById(id);
            if (bike == null)
            {
                return NotFound();                  // NotFoundResult: HTTP 404
            }
            return View(bike);
        }

        // GET /Motorbike/Data/3 -> JSON (JsonResult)
        public ActionResult Data(int id)
        {
            Motorbike? bike = _repository.GetById(id);
            if (bike == null)
            {
                return NotFound();
            }

            // An anonymous object chooses exactly which values leave the server
            return Json(new
            {
                bike.Id,
                bike.Name,
                Brand = bike.Brand?.Name,
                Category = bike.Category?.Name,
                bike.Price,
                bike.SalePrice,
                Stock = bike.StockQuantity,
                bike.InStock
            });
        }

        // GET /Motorbike/Export -> downloads motorbikes.csv (FileContentResult)
        public ActionResult Export()
        {
            var csv = new StringBuilder();
            csv.AppendLine("Id,Name,Brand,Price,SalePrice,Stock");
            foreach (Motorbike b in _repository.GetAll())
            {
                // Invariant culture: 31500000 (not 31.500.000), readable by any program
                csv.AppendLine(string.Join(",",
                    b.Id,
                    "\"" + b.Name + "\"",
                    b.Brand?.Name,
                    b.Price.ToString(CultureInfo.InvariantCulture),
                    b.SalePrice.ToString(CultureInfo.InvariantCulture),
                    b.StockQuantity));
            }

            // UTF-8 with a byte order mark (preamble), so that Excel reads it correctly
            byte[] preamble = Encoding.UTF8.GetPreamble();
            byte[] content = Encoding.UTF8.GetBytes(csv.ToString());
            byte[] bytes = preamble.Concat(content).ToArray();
            return File(bytes, "text/csv", "motorbikes.csv");
        }

        // GET /Motorbike/Find?name=vision -> redirects to the first match
        public ActionResult Find(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return BadRequest("The 'name' parameter is required.");   // HTTP 400
            }

            Motorbike? bike = _repository.GetAll().FirstOrDefault(
                m => m.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
            if (bike == null)
            {
                return NotFound("No motorbike matches '" + name + "'.");
            }

            // RedirectToActionResult: HTTP 302 to /Motorbike/Details/{id}
            return RedirectToAction("Details", new { id = bike.Id });
        }
    }
}
