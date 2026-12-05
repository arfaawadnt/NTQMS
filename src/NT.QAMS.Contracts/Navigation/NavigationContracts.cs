namespace NT.QAMS.Contracts.Navigation;

/// <summary>One page offered to the caller in their menu.</summary>
/// <param name="Page">Stable page key; the SPA resolves its route and icon from its own catalogue.</param>
/// <param name="LabelKey">i18n key of the name to show.</param>
public sealed record NavigationItemDto(string Page, string LabelKey);

/// <summary>One module of the caller's menu, with the pages they are offered in it.</summary>
/// <param name="Key">Module key, stable within the view.</param>
/// <param name="LabelKey">i18n key of the module's name.</param>
/// <param name="Items">Pages in display order; never empty.</param>
public sealed record NavigationGroupDto(string Key, string LabelKey, IReadOnlyList<NavigationItemDto> Items);

/// <summary>The caller's effective menu: their client's view, filtered to what they may be offered.</summary>
/// <param name="ViewCode">Code of the menu view the menu was resolved from.</param>
/// <param name="ViewVersion">Version of that view, so a cached menu can be told from a changed one.</param>
/// <param name="Groups">Modules in sidebar order.</param>
public sealed record NavigationDto(string ViewCode, int ViewVersion, IReadOnlyList<NavigationGroupDto> Groups);

/// <summary>A menu view as the control plane lists it: its whole arrangement, unfiltered by any role.</summary>
/// <param name="AssignedClients">Clients on this view; for NT Standard this includes clients never assigned one.</param>
public sealed record MenuViewDto(
    Guid Id,
    string Code,
    string Name,
    bool IsSystem,
    int Version,
    int AssignedClients,
    IReadOnlyList<NavigationGroupDto> Groups);

/// <summary>Puts a client on the menu view with this code.</summary>
public sealed record AssignMenuViewRequest(string MenuViewCode);
