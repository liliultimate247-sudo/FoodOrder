using System.ComponentModel.DataAnnotations;

namespace MotoShop.Models.Enums
{
    // A fixed set of values; each value is stored as a number (1, 2, 3)
    public enum TransmissionType
    {
        // [Display] holds the readable text shown to users
        [Display(Name = "Semi-automatic")]
        SemiAutomatic = 1,

        [Display(Name = "Automatic (CVT)")]
        Automatic = 2,

        [Display(Name = "Manual clutch")]
        Manual = 3
    }
}
