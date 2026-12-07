using System;
using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Text.RegularExpressions;
using MotoShop.Models.ValueObjects;

namespace MotoShop.Models.Entities
{
    public class Customer
    {
        public const int MinimumAge = 18;

        // 0 followed by exactly 9 digits
        private static readonly Regex PhonePattern = new Regex(@"^0\d{9}$");

        // The only way to create a Customer: every value is validated here,
        // so an invalid Customer object can never exist
        public Customer(string fullName, string email, string phone,
                        DateOnly dateOfBirth, Address address)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                throw new ArgumentException("The full name is required.",
                    nameof(fullName));
            }
            if (address == null)
            {
                throw new ArgumentNullException(nameof(address));
            }

            FullName = fullName.Trim();
            Email = ValidateEmail(email);
            Phone = ValidatePhone(phone);
            DateOfBirth = ValidateDateOfBirth(dateOfBirth);
            Address = address;
        }

        public int Id { get; set; }

        // private set: can be read everywhere but changed only inside this class
        [Display(Name = "Full name")]
        public string FullName { get; private set; }

        [Display(Name = "Email")]
        public string Email { get; private set; }

        [Display(Name = "Phone")]
        public string Phone { get; private set; }

        [Display(Name = "Date of birth")]
        [DisplayFormat(DataFormatString = "{0:dd/MM/yyyy}")]
        public DateOnly DateOfBirth { get; private set; }

        // A value object inside an entity
        [Display(Name = "Address")]
        public Address Address { get; private set; }

        // Computed from the date of birth, so it is always up to date
        [Display(Name = "Age")]
        public int Age
        {
            get
            {
                DateOnly today = DateOnly.FromDateTime(DateTime.Today);
                return CalculateAge(DateOfBirth, today);
            }
        }

        // Changes also go through the same validation as the constructor
        public void ChangeEmail(string email)
        {
            Email = ValidateEmail(email);
        }

        public void ChangeAddress(Address address)
        {
            if (address == null)
            {
                throw new ArgumentNullException(nameof(address));
            }
            Address = address;
        }

        // public static: can be tested with any "today" (see CustomerTests)
        public static int CalculateAge(DateOnly dateOfBirth, DateOnly today)
        {
            int age = today.Year - dateOfBirth.Year;
            if (dateOfBirth > today.AddYears(-age))
            {
                age--;                                  // birthday not reached yet
            }
            return age;
        }

        private static string ValidateEmail(string email)
        {
            // MailAddress.TryCreate checks the format without throwing an exception
            MailAddress? parsed;
            if (string.IsNullOrWhiteSpace(email)
                || !MailAddress.TryCreate(email.Trim(), out parsed))
            {
                throw new ArgumentException($"'{email}' is not a valid email address.",
                    nameof(email));
            }

            // Normalise: store every email in the same form
            return email.Trim().ToLowerInvariant();
        }

        private static string ValidatePhone(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone) || !PhonePattern.IsMatch(phone))
            {
                throw new ArgumentException(
                    $"'{phone}' is not a valid mobile number " +
                    "(10 digits starting with 0).",
                    nameof(phone));
            }
            return phone;
        }

        private static DateOnly ValidateDateOfBirth(DateOnly dateOfBirth)
        {
            DateOnly today = DateOnly.FromDateTime(DateTime.Today);
            if (CalculateAge(dateOfBirth, today) < MinimumAge)
            {
                throw new ArgumentOutOfRangeException(nameof(dateOfBirth),
                    $"Customers must be at least {MinimumAge} years old.");
            }
            return dateOfBirth;
        }
    }
}
