// Controllers/ControllerExtensions.cs
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
namespace SubHub.Api.Controllers;
public static class ControllerExtensions
{
    public static int CurrentUserId(this ControllerBase c) =>
        int.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
