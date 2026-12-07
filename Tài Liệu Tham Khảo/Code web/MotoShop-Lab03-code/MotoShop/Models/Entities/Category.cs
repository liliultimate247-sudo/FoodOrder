using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using MotoShop.Models.Enums;

namespace MotoShop.Models.Entities
{
    public class Category
    {
        public int Id { get; set; }

        // [Display]: the label that DisplayNameFor shows in a view
        [Display(Name = "Category")]
        public string Name { get; set; } = string.Empty;

        // An enum instead of free text: a typing mistake becomes a compiler error
        [Display(Name = "Transmission")]
        public TransmissionType Transmission { get; set; }

        // NullDisplayText: what DisplayFor shows when the value is null
        [Display(Name = "Description")]
        [DisplayFormat(NullDisplayText = "(no description)")]
        public string? Description { get; set; }

        // Computed properties: only a get accessor, recalculated on every read
        [Display(Name = "URL slug")]
        public string Slug
        {
            get { return Name.Trim().ToLowerInvariant().Replace(' ', '-'); }
        }

        [Display(Name = "Transmission type")]
        public string TransmissionName
        {
            get { return Transmission.GetDisplayName(); }
        }

        // Navigation property (added in Exercise 3): one category has many motorbikes
        public List<Motorbike> Motorbikes { get; } = new List<Motorbike>();
    }
}
