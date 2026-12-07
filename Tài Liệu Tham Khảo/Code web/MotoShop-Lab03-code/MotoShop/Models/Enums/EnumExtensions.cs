using System;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace MotoShop.Models.Enums
{
    public static class EnumExtensions
    {
        // "this Enum value" makes it an extension method: any enum value can call it
        public static string GetDisplayName(this Enum value)
        {
            // Find the enum member by name, e.g. "Automatic"
            MemberInfo[] members = value.GetType().GetMember(value.ToString());
            if (members.Length > 0)
            {
                // Read its [Display] attribute (null if the member has none)
                var display = members[0].GetCustomAttribute<DisplayAttribute>();
                if (display != null)
                {
                    return display.GetName() ?? value.ToString();
                }
            }

            // No [Display]: use the member name
            return value.ToString();
        }
    }
}
