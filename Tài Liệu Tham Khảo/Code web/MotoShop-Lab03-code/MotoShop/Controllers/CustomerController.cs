using System;
using Microsoft.AspNetCore.Mvc;
using MotoShop.Data.Repositories;
using MotoShop.Models.Entities;
using MotoShop.Models.Inputs;
using MotoShop.Models.ValueObjects;

namespace MotoShop.Controllers
{
    public class CustomerController : Controller
    {
        private readonly ICustomerRepository _customers;

        public CustomerController(ICustomerRepository customers)
        {
            _customers = customers;
        }

        // GET /Customer
        public ActionResult Index()
        {
            return View(_customers.GetAll());
        }

        // GET /Customer/Details/4
        public ActionResult Details(int id)
        {
            Customer? customer = _customers.GetById(id);
            if (customer == null)
            {
                return NotFound();
            }
            return View(customer);
        }

        // GET /Customer/Create -> shows an empty form
        [HttpGet]
        public ActionResult Create()
        {
            return View(new CustomerInput());
        }

        // POST /Customer/Create -> the form fields are bound to CustomerInput
        [HttpPost]
        [ValidateAntiForgeryToken]      // rejects posts that do not come from our form
        public ActionResult Create(CustomerInput input)
        {
            try
            {
                // The Model validates the data: invalid values throw ArgumentException
                var address = new Address(input.Address.Street, input.Address.Ward,
                                          input.Address.City);
                var customer = new Customer(input.FullName, input.Email, input.Phone,
                                            input.DateOfBirth, address);
                _customers.Add(customer);

                // Post/Redirect/Get: TempData survives exactly one redirect
                TempData["Message"] = "Customer " + customer.FullName + " was created.";
                return RedirectToAction("Details", new { id = customer.Id });
            }
            catch (ArgumentException ex)    // also catches ArgumentOutOfRangeException
            {
                // Show the form again with the values the user typed and the reason
                ViewData["Error"] = ex.Message;
                return View(input);
            }
        }
    }
}
