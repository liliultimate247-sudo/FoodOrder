using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MotoShop.Data.Repositories;
using MotoShop.Models.Entities;
using MotoShop.Models.Inputs;

namespace MotoShop.Controllers
{
    public class OrderController : Controller
    {
        private readonly IOrderRepository _orders;
        private readonly ICustomerRepository _customers;
        private readonly IMotorbikeRepository _motorbikes;

        // Several services can be injected into one controller
        public OrderController(IOrderRepository orders, ICustomerRepository customers,
                               IMotorbikeRepository motorbikes)
        {
            _orders = orders;
            _customers = customers;
            _motorbikes = motorbikes;
        }

        // GET /Order
        public ActionResult Index()
        {
            return View(_orders.GetAll());
        }

        // GET /Order/Details/1
        public ActionResult Details(int id)
        {
            Order? order = _orders.GetById(id);
            if (order == null)
            {
                return NotFound();
            }
            return View(order);
        }

        // GET /Order/Create -> a form with one customer and three empty lines
        [HttpGet]
        public ActionResult Create()
        {
            var input = new OrderInput();
            input.Lines.Add(new OrderLineInput());
            input.Lines.Add(new OrderLineInput());
            input.Lines.Add(new OrderLineInput());
            FillLists();
            return View(input);
        }

        // POST /Order/Create -> Lines[0].MotorbikeId, Lines[1]... become a list
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(OrderInput input)
        {
            Customer? customer = _customers.GetById(input.CustomerId);
            if (customer == null)
            {
                return BadRequest("Unknown customer.");
            }

            var order = new Order(_orders.NextId(), customer, DateTime.Now);
            try
            {
                // Skip the lines in which no motorbike was chosen
                var usedLines = input.Lines.Where(l => l.MotorbikeId > 0);
                foreach (OrderLineInput line in usedLines)
                {
                    Motorbike? bike = _motorbikes.GetById(line.MotorbikeId);
                    if (bike == null)
                    {
                        return BadRequest("Unknown motorbike " + line.MotorbikeId);
                    }

                    // The Model checks the quantity and the stock
                    order.AddItem(bike, line.Quantity);
                }
                if (order.Items.Count == 0)
                {
                    throw new InvalidOperationException(
                        "Choose at least one motorbike.");
                }
            }
            catch (Exception ex) when (ex is ArgumentException
                                       || ex is InvalidOperationException)
            {
                // Business rule broken: show the form again with the message
                ViewData["Error"] = ex.Message;
                FillLists();
                return View(input);
            }

            _orders.Add(order);
            TempData["Message"] = "Order #" + order.Id + " was created.";
            return RedirectToAction("Details", new { id = order.Id });
        }

        // POST /Order/Confirm/6, /Order/Deliver/6, /Order/Cancel/6
        // State changes use POST: a GET request must never change data
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Confirm(int id)
        {
            return ChangeStatus(id, o => o.Confirm(), "confirmed");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Deliver(int id)
        {
            return ChangeStatus(id, o => o.MarkDelivered(), "delivered");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Cancel(int id)
        {
            return ChangeStatus(id, o => o.Cancel(), "cancelled");
        }

        // private: a helper method, not an action (it cannot be reached by a URL)
        private ActionResult ChangeStatus(int id, Action<Order> change, string doneText)
        {
            Order? order = _orders.GetById(id);
            if (order == null)
            {
                return NotFound();
            }

            try
            {
                change(order);                          // the Model enforces the rules
                TempData["Message"] = "Order #" + id + " was " + doneText + ".";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;  // e.g. "Cannot deliver an order ..."
            }
            return RedirectToAction("Details", new { id = id });
        }

        // ViewBag carries the drop-down lists, which are not part of the input model
        private void FillLists()
        {
            ViewBag.Customers = new SelectList(_customers.GetAll(), "Id", "FullName");
            ViewBag.Motorbikes = new SelectList(
                _motorbikes.GetAll().Where(m => m.InStock), "Id", "Name");
        }
    }
}
