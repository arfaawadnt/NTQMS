using MediatR;
using Microsoft.AspNetCore.Mvc;
using NT.QAMS.Application.Navigation;
using NT.QAMS.Application.Tenancy.Commands;
using NT.QAMS.Application.Tenancy.Queries;
using NT.QAMS.Contracts.Navigation;
using NT.QAMS.Contracts.Tenancy;

namespace NT.QAMS.WebApi.Controllers;

/// <summary>Control-plane tenant administration. Thin by law: bind → send → map.</summary>
[ApiController]
[Route("api/tenants")]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = Roles.PlatformAdmin)]
public sealed class TenantsController(ISender sender) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Provision(
        ProvisionTenantRequest request, CancellationToken cancellationToken)
    {
        var tenantId = await sender.Send(
            new ProvisionTenantCommand(
                request.Identifier, request.Name,
                request.AdminEmail, request.AdminDisplayName, request.AdminPassword, request.MenuViewCode),
            cancellationToken);

        return CreatedAtAction(nameof(GetAll), new { id = tenantId }, new { id = tenantId });
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<TenantDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetTenantsQuery(), cancellationToken));

    /// <summary>Puts a client on a menu view; its users see the new menu at their next load.</summary>
    [HttpPut("{id:guid}/menu-view")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AssignMenuView(
        Guid id, AssignMenuViewRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new AssignClientMenuViewCommand(id, request.MenuViewCode), cancellationToken);
        return NoContent();
    }

    /// <summary>One client's menu as the designer opens it: its arrangement and the pages left out.</summary>
    [HttpGet("{id:guid}/navigation")]
    [ProducesResponseType(typeof(ClientNavigationDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetNavigation(Guid id, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClientNavigationQuery(id), cancellationToken));

    /// <summary>Saves the client's own arrangement of its menu; the reason is recorded with the change.</summary>
    [HttpPut("{id:guid}/navigation")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SaveNavigation(
        Guid id, SaveClientNavigationRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(
            new CustomizeClientMenuCommand(id, request.Groups, request.Hidden, request.Reason, request.Revision),
            cancellationToken);
        return NoContent();
    }

    /// <summary>Discards the client's own arrangement so that it follows its view again.</summary>
    [HttpPost("{id:guid}/navigation/reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ResetNavigation(
        Guid id, ResetClientNavigationRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new ResetClientMenuCommand(id, request.Reason, request.Revision), cancellationToken);
        return NoContent();
    }
}
