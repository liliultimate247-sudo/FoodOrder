using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using MotoShop.Models.Entities;
using MotoShop.Models.Enums;
using MotoShop.Models.Testing;
using MotoShop.Models.ValueObjects;

namespace MotoShop.Controllers
{
    // Runs test cases against the Model and shows the results in the browser
    public class ModelTestController : Controller
    {
        // ---------- Exercise 3: Motorbike ----------
        // A fresh motorbike for every test, so the tests do not affect each other
        private static Motorbike NewBike(int id = 99, decimal price = 40000000m,
                                         int stock = 0)
        {
            var bike = new Motorbike
            {
                Id = id,
                Name = "Test bike " + id,
                BrandId = 1,
                CategoryId = 1,
                EngineCapacity = 125,
                Price = price,
                ReleaseDate = new DateOnly(2026, 1, 1)
            };
            if (stock > 0) bike.Restock(stock);
            return bike;
        }

        public ActionResult MotorbikeTests()
        {
            var results = new List<TestResult>();

            results.Add(ModelTest.Run(
                "SalePrice equals Price when there is no discount", () =>
                {
                    Motorbike bike = NewBike();
                    ModelTest.Expect(bike.SalePrice == bike.Price,
                                     "SalePrice should equal Price");
                }));

            results.Add(ModelTest.Run("ApplyDiscount(10) reduces the sale price by 10%",
                () =>
                {
                    Motorbike bike = NewBike(price: 40000000m);     // arrange
                    bike.ApplyDiscount(10);                         // act
                    ModelTest.Expect(bike.SalePrice == 36000000m,   // assert
                                     "SalePrice was " + bike.SalePrice);
                }));

            // The guard clause must reject a value above MaxDiscountPercent (50)
            results.Add(ModelTest.Run("ApplyDiscount(60) is rejected",
                () => ModelTest.ExpectThrows<ArgumentOutOfRangeException>(
                    () => NewBike().ApplyDiscount(60))));

            results.Add(ModelTest.Run("Restock(5) increases the stock",
                () =>
                {
                    Motorbike bike = NewBike(stock: 3);
                    bike.Restock(5);
                    ModelTest.Expect(bike.StockQuantity == 8,
                                     "stock was " + bike.StockQuantity);
                }));

            results.Add(ModelTest.Run("Selling more than the stock is rejected",
                () => ModelTest.ExpectThrows<InvalidOperationException>(
                    () => NewBike(stock: 2).Sell(3))));

            results.Add(ModelTest.Run("InStock is false when the stock is 0",
                () => ModelTest.Expect(!NewBike().InStock, "InStock should be false")));

            // One shared view (Views/ModelTest/Results.cshtml) for every test page
            ViewData["Title"] = "Motorbike model tests";
            return View("Results", results);
        }

        // ---------- Exercise 4: Customer ----------
        // Address is immutable, so one shared sample address is safe
        private static readonly Address SampleAddress =
            new Address("12 Nguyen Hue", "Ben Nghe Ward", "Ho Chi Minh City");

        private static Customer NewCustomer(string email = "an.nguyen@gmail.com",
            string phone = "0901234567", DateOnly? dateOfBirth = null)
        {
            DateOnly birth = dateOfBirth ?? new DateOnly(1998, 4, 12);
            return new Customer("Nguyen Van An", email, phone, birth, SampleAddress);
        }

        public ActionResult CustomerTests()
        {
            DateOnly today = DateOnly.FromDateTime(DateTime.Today);
            var results = new List<TestResult>();

            results.Add(ModelTest.Run(
                "A valid customer is created and the email is normalised", () =>
                {
                    // Spaces and upper case must be removed by the Model
                    Customer customer = NewCustomer(email: "  An.Nguyen@Gmail.com ");
                    ModelTest.Expect(customer.Email == "an.nguyen@gmail.com",
                                     "email was '" + customer.Email + "'");
                }));

            results.Add(ModelTest.Run("An invalid email is rejected",
                () => ModelTest.ExpectThrows<ArgumentException>(
                    () => NewCustomer(email: "not-an-email"))));

            results.Add(ModelTest.Run("An invalid phone number is rejected",
                () => ModelTest.ExpectThrows<ArgumentException>(
                    () => NewCustomer(phone: "12345"))));

            results.Add(ModelTest.Run("A customer younger than 18 is rejected",
                () => ModelTest.ExpectThrows<ArgumentOutOfRangeException>(
                    () => NewCustomer(dateOfBirth: today.AddYears(-17)))));

            results.Add(ModelTest.Run("Age is one less before this year's birthday",
                () =>
                {
                    int age = Customer.CalculateAge(new DateOnly(2000, 12, 31),
                                                    new DateOnly(2026, 12, 30));
                    ModelTest.Expect(age == 25, "age was " + age);
                }));

            results.Add(ModelTest.Run("Two addresses with the same values are equal",
                () =>
                {
                    var a = new Address("1 Le Loi", "Ben Thanh Ward", "HCMC");
                    var b = new Address("1 Le Loi", "Ben Thanh Ward", "HCMC");

                    // == uses the operator defined in Address, which compares values
                    ModelTest.Expect(a == b, "addresses should be compared by value");
                }));

            results.Add(ModelTest.Run("ChangeAddress replaces the address",
                () =>
                {
                    Customer customer = NewCustomer();

                    // WithStreet: a copy of the address with one value changed
                    Address newAddress = SampleAddress.WithStreet("99 Hai Ba Trung");
                    customer.ChangeAddress(newAddress);
                    ModelTest.Expect(customer.Address.Street == "99 Hai Ba Trung",
                                     "the address was not changed");
                }));

            ViewData["Title"] = "Customer model tests";
            return View("Results", results);
        }

        // ---------- Exercise 5: Order ----------
        private static Order NewOrder()
        {
            return new Order(100, NewCustomer(), DateTime.Now);
        }

        public ActionResult OrderTests()
        {
            var results = new List<TestResult>();

            results.Add(ModelTest.Run("A new order is pending and empty",
                () =>
                {
                    Order order = NewOrder();
                    ModelTest.Expect(order.Status == OrderStatus.Pending
                                     && order.Items.Count == 0,
                                     "unexpected initial state");
                }));

            results.Add(ModelTest.Run("Adding the same motorbike twice merges the line",
                () =>
                {
                    Order order = NewOrder();
                    Motorbike bike = NewBike(stock: 5);
                    order.AddItem(bike);
                    order.AddItem(bike, 2);                 // same motorbike again
                    ModelTest.Expect(order.Items.Count == 1
                                     && order.Items[0].Quantity == 3,
                                     "the lines were not merged");
                }));

            results.Add(ModelTest.Run("Total is the sum of the line totals",
                () =>
                {
                    // 2 x 30,000,000 + 1 x 10,000,000 = 70,000,000
                    Order order = NewOrder();
                    order.AddItem(NewBike(id: 1, price: 30000000m, stock: 5), 2);
                    order.AddItem(NewBike(id: 2, price: 10000000m, stock: 5));
                    ModelTest.Expect(order.Total == 70000000m,
                                     "Total was " + order.Total);
                }));

            results.Add(ModelTest.Run("Ordering more than the stock is rejected",
                () => ModelTest.ExpectThrows<InvalidOperationException>(
                    () => NewOrder().AddItem(NewBike(stock: 1), 2))));

            results.Add(ModelTest.Run("An empty order cannot be confirmed",
                () => ModelTest.ExpectThrows<InvalidOperationException>(
                    () => NewOrder().Confirm())));

            results.Add(ModelTest.Run("Confirming an order reduces the stock",
                () =>
                {
                    Motorbike bike = NewBike(stock: 5);
                    Order order = NewOrder();
                    order.AddItem(bike, 2);
                    order.Confirm();                        // 5 - 2 = 3 left
                    ModelTest.Expect(bike.StockQuantity == 3,
                                     "stock was " + bike.StockQuantity);
                }));

            results.Add(ModelTest.Run("Items cannot be added after confirmation",
                () =>
                {
                    Motorbike bike = NewBike(stock: 5);
                    Order order = NewOrder();
                    order.AddItem(bike);
                    order.Confirm();
                    ModelTest.ExpectThrows<InvalidOperationException>(
                        () => order.AddItem(bike));
                }));

            results.Add(ModelTest.Run("Cancelling a confirmed order restores the stock",
                () =>
                {
                    Motorbike bike = NewBike(stock: 5);
                    Order order = NewOrder();
                    order.AddItem(bike, 2);
                    order.Confirm();
                    order.Cancel();                         // the 2 units go back
                    ModelTest.Expect(bike.StockQuantity == 5
                                     && order.Status == OrderStatus.Cancelled,
                                     "stock or status is wrong");
                }));

            results.Add(ModelTest.Run("The unit price is fixed when the item is added",
                () =>
                {
                    Motorbike bike = NewBike(price: 40000000m, stock: 5);
                    Order order = NewOrder();
                    order.AddItem(bike);
                    bike.ApplyDiscount(50);                 // price changes later
                    ModelTest.Expect(order.Items[0].UnitPrice == 40000000m,
                                     "the unit price changed");
                }));

            ViewData["Title"] = "Order model tests";
            return View("Results", results);
        }
    }
}
