using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace FoodOrder.Models.Enums;

public static class EnumExtensions
{
    // "this Enum value" biến nó thành extension method: mọi giá trị enum đều gọi được
    public static string GetDisplayName(this Enum value)
    {
        MemberInfo[] members = value.GetType().GetMember(value.ToString());
        if (members.Length > 0)
        {
            var display = members[0].GetCustomAttribute<DisplayAttribute>();
            if (display != null)
            {
                return display.GetName() ?? value.ToString();
            }
        }
        // Không có [Display]: dùng tên thành viên
        return value.ToString();
    }
}
