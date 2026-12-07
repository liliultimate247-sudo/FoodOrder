using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MotoShop.Data.Repositories;
using MotoShop.Models.Entities;
using MotoShop.Models.Inputs;
using MotoShop.Models.ViewModels;

namespace MotoShop.Controllers
{
    // Attribute routing: every URL of this controller starts with /catalog
    [Route("catalog")]
    public class CatalogController : Controller
    {
        // Allowed values of ?sort= and the text shown for each one
        private static readonly Dictionary<string, string> SortChoices =
            new Dictionary<string, string>
            {
                { "name", "Name" },
                { "price_asc", "Price: low to high" },
                { "price_desc", "Price: high to low" },
                { "newest", "Newest" }
            };

        private readonly IMotorbikeRepository _repository;

        public CatalogController(IMotorbikeRepository repository)
        {
            _repository = repository;
        }

        // GET /catalog?brand=honda&minPrice=20000000&sort=price_desc&page=1
        // [FromQuery]: the properties of the filter are read from the query string
        [HttpGet("")]
        public ActionResult Index([FromQuery] MotorbikeFilter filter)
        {
            IEnumerable<Motorbike> query = _repository.GetAll();

            // Apply only the filters that were actually given
            if (!string.IsNullOrWhiteSpace(filter.Brand))
            {
                query = query.Where(m => m.Brand != null && string.Equals(
                    m.Brand.Code, filter.Brand, StringComparison.OrdinalIgnoreCase));
            }
            if (filter.MinPrice.HasValue)
            {
                decimal min = filter.MinPrice.Value;
                query = query.Where(m => m.SalePrice >= min);
            }
            if (filter.MaxPrice.HasValue)
            {
                decimal max = filter.MaxPrice.Value;
                query = query.Where(m => m.SalePrice <= max);
            }
            if (filter.InStockOnly)
            {
                query = query.Where(m => m.InStock);
            }

            // An unknown sort value falls back to sorting by name
            switch (filter.Sort)
            {
                case "price_asc":
                    query = query.OrderBy(m => m.SalePrice);
                    break;
                case "price_desc":
                    query = query.OrderByDescending(m => m.SalePrice);
                    break;
                case "newest":
                    query = query.OrderByDescending(m => m.ReleaseDate);
                    break;
                default:
                    query = query.OrderBy(m => m.Name,
                                          StringComparer.OrdinalIgnoreCase);
                    break;
            }

            List<Motorbike> all = query.ToList();
            int pageSize = MotorbikeFilter.PageSize;
            int pageCount = (int)Math.Ceiling(all.Count / (double)pageSize);
            int totalPages = Math.Max(1, pageCount);

            // Never trust input: keep the page number between 1 and the last page
            filter.Page = Math.Clamp(filter.Page, 1, totalPages);

            var model = new CatalogViewModel();
            model.Filter = filter;
            model.Items = all.Skip((filter.Page - 1) * pageSize)
                             .Take(pageSize)
                             .ToList();
            model.TotalCount = all.Count;
            model.TotalPages = totalPages;

            // SelectList(items, value field, text field, selected value)
            model.BrandOptions = new SelectList(_repository.GetBrands(), "Code", "Name",
                                                filter.Brand?.ToUpperInvariant());
            model.SortOptions = new SelectList(SortChoices, "Key", "Value",
                                               filter.Sort);
            return View(model);
        }

        // GET /catalog/brands/honda   ({code:alpha}: letters only, otherwise 404)
        [HttpGet("brands/{code:alpha}")]
        public ActionResult ByBrand([FromRoute] string code)
        {
            Brand? brand = _repository.GetBrandByCode(code);
            if (brand == null)
            {
                return NotFound("No brand with code '" + code + "'.");
            }
            return View(brand);
        }

        // GET /catalog/motorbikes/3   ({id:int:min(1)}: a whole number of at least 1)
        [HttpGet("motorbikes/{id:int:min(1)}")]
        public ActionResult Item(int id)
        {
            Motorbike? bike = _repository.GetById(id);
            if (bike == null)
            {
                return NotFound();
            }

            // Reuse the view of another controller by giving its full path
            return View("~/Views/Motorbike/Details.cshtml", bike);
        }
    }
}
