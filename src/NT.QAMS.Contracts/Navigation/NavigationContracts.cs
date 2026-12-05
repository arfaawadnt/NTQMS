namespace NT.QAMS.Contracts.Navigation;

/// <summary>A name written for one client, in up to three languages; English is the fallback.</summary>
public sealed record MenuLabelDto(string? En, string? Ar, string? Fr);

/// <summary>One page offered to the caller in their menu.</summary>
/// <param name="Page">Stable page key; the SPA resolves its route and icon from its own catalogue.</param>
/// <param name="LabelKey">i18n key of the name to show.</param>
/// <param name="Label">The client's own name for the page; when present it is shown instead of the key.</param>
public sealed record NavigationItemDto(string Page, string LabelKey, MenuLabelDto? Label = null);

/// <summary>One module of the caller's menu, with the pages they are offered in it.</summary>
/// <param name="Key">Module key, stable within the view.</param>
/// <param name="LabelKey">i18n key of the module's name; null for a module only this client has.</param>
/// <param name="Items">Pages in display order.</param>
/// <param name="Label">The client's own name for the module; when present it is shown instead of the key.</param>
public sealed record NavigationGroupDto(
    string Key, string? LabelKey, IReadOnlyList<NavigationItemDto> Items, MenuLabelDto? Label = null);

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

/// <summary>
/// One client's menu as the platform's designer opens it: the effective
/// arrangement before any role filtering, and the pages left out of it.
/// </summary>
/// <param name="IsCustomized">True when the client has its own arrangement rather than its view as shipped.</param>
/// <param name="BaseViewVersion">Version of the view the arrangement was made against; null without one.</param>
/// <param name="Revision">Quote this back when saving, so a concurrent change is detected.</param>
/// <param name="AlwaysOffered">Pages that may not be left out of a client's menu.</param>
public sealed record ClientNavigationDto(
    Guid ClientId,
    string ClientName,
    string ViewCode,
    string ViewName,
    int ViewVersion,
    bool IsCustomized,
    int? BaseViewVersion,
    int Revision,
    string? ChangeReason,
    IReadOnlyList<NavigationGroupDto> Groups,
    IReadOnlyList<NavigationItemDto> Hidden,
    IReadOnlyList<string> AlwaysOffered);

/// <summary>A page placed in a client's menu, with the client's own name for it if any.</summary>
public sealed record CustomMenuItemRequest(string Page, MenuLabelDto? Label);

/// <summary>A module of a client's menu; a module the view does not have needs a <c>Label</c>.</summary>
public sealed record CustomMenuGroupRequest(string Key, MenuLabelDto? Label, IReadOnlyList<CustomMenuItemRequest> Items);

/// <summary>Saves a client's whole menu arrangement, with the reason for the change.</summary>
public sealed record SaveClientNavigationRequest(
    IReadOnlyList<CustomMenuGroupRequest> Groups, IReadOnlyList<string> Hidden, string Reason, int Revision);

/// <summary>Discards a client's own arrangement so that it follows its view again.</summary>
public sealed record ResetClientNavigationRequest(string Reason, int Revision);
