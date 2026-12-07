using System;
using System.ComponentModel.DataAnnotations;

namespace MotoShop.Models.Inputs
{
    // Input model for the customer form. Customer itself cannot be bound directly:
    // it has no parameterless constructor and its setters are private.
    public class CustomerInput
    {
        // [Display] only sets the label text; validation rules come in Lab 4
        [Display(Name = "Full name")]
        public string FullName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string Phone { get; set; } = string.Empty;

        [Display(Name = "Date of birth")]
        public DateOnly DateOfBirth { get; set; } = new DateOnly(2000, 1, 1);

        // Nested object: bound from fields named Address.Street, Address.Ward, ...
        public AddressInput Address { get; set; } = new AddressInput();
    }

    public class AddressInput
    {
        public string Street { get; set; } = string.Empty;
        public string Ward { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
    }
}
