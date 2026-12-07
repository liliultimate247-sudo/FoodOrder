using System;

namespace MotoShop.Models.ValueObjects
{
    // A value object: no Id, immutable (get-only properties), compared by its values
    public sealed class Address
    {
        public Address(string street, string ward, string city)
        {
            Street = street;
            Ward = ward;
            City = city;
        }

        // Get-only properties: set once in the constructor, never changed
        public string Street { get; }
        public string Ward { get; }
        public string City { get; }

        // "Changing" a value object means creating a modified copy
        public Address WithStreet(string street)
        {
            return new Address(street, Ward, City);
        }

        // Value equality: two addresses are equal when all their values are equal
        public override bool Equals(object? obj)
        {
            Address? other = obj as Address;
            if (other == null)
            {
                return false;
            }
            return Street == other.Street && Ward == other.Ward && City == other.City;
        }

        // Equal objects must return the same hash code
        public override int GetHashCode()
        {
            return HashCode.Combine(Street, Ward, City);
        }

        // Make == and != compare values too (by default they compare references)
        public static bool operator ==(Address? left, Address? right)
        {
            return Equals(left, right);
        }

        public static bool operator !=(Address? left, Address? right)
        {
            return !Equals(left, right);
        }

        // Used when the address is written in a view: @customer.Address
        public override string ToString()
        {
            return Street + ", " + Ward + ", " + City;
        }
    }
}
