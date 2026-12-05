using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NT.QAMS.Application.Navigation;
using NT.QAMS.Contracts.Navigation;

namespace NT.QAMS.WebApi.Controllers;

/// <summary>
/// The caller's own menu. Open to every authenticated user, like
/// <c>auth/me/privileges</c>: it describes what the caller is offered and exposes
/// no record data, so it carries no permission gate of its own.
/// </summary>
[ApiController]
[Route("api/navigation")]
[Authorize]
public sealed class NavigationController(ISender sender) : ControllerBase
{
    /// <summary>The menu view assigned to the caller's client, filtered to the pages their role is offered.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(NavigationDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Mine(CancellationToken ct) =>
        Ok(await sender.Send(new GetMyNavigationQuery(), ct));
}

/// <summary>Control-plane catalogue of menu views (platform administrators only).</summary>
[ApiController]
[Route("api/platform/menu-views")]
[Authorize(Roles = Roles.PlatformAdmin)]
public sealed class MenuViewsController(ISender sender) : ControllerBase
{
    /// <summary>Every menu view with its modules and pages, and how many clients are on it.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<MenuViewDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await sender.Send(new GetMenuViewsQuery(), ct));
}
