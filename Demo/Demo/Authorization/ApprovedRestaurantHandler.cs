using System.Security.Claims;
using Demo.Models.Entities;
using Demo.Models.Enums;
using Microsoft.AspNetCore.Authorization;

namespace Demo.Authorization;

/// <summary>
/// Resource-based authorization handler ensuring that only an Admin
/// or the actual owner of an Approved restaurant can access its management functions.
/// </summary>
public class ApprovedRestaurantHandler : AuthorizationHandler<ApprovedRestaurantRequirement, Restaurant>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ApprovedRestaurantRequirement requirement,
        Restaurant resource)
    {
        if (context.User.IsInRole("Admin"))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Task.CompletedTask;
        }

        if (context.User.IsInRole("RestaurantOwner") &&
            string.Equals(resource.OwnerId, userId, StringComparison.Ordinal) &&
            resource.ApprovalStatus == RestaurantApprovalStatus.Approved)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
