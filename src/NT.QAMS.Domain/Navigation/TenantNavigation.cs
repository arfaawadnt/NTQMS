using NT.QAMS.SharedKernel.Primitives;

namespace NT.QAMS.Domain.Navigation;

/// <summary>A client was put on a menu view, at provisioning or by a later change.</summary>
public sealed record ClientMenuViewAssigned(Guid ClientId, Guid MenuViewId, string MenuViewCode) : DomainEvent;

/// <summary>The platform saved an arrangement of the menu for one client, with the reason given.</summary>
public sealed record ClientMenuCustomized(Guid ClientId, string MenuViewCode, int Revision, string Reason) : DomainEvent;

/// <summary>The platform discarded a client's own arrangement, returning it to its view as shipped.</summary>
public sealed record ClientMenuReset(Guid ClientId, string MenuViewCode, int Revision, string Reason) : DomainEvent;

/// <summary>
/// Control-plane aggregate: which menu view a client is on, and the client's own
/// arrangement of it when the platform has made one. One row per client; a
/// client without a row is on the NT Standard view as shipped.
/// <para>
/// It lives in the saas schema outside RLS, not with the client's own data,
/// because only the platform maintains it — a client's users read the resolved
/// menu and never this record. For that reason the client is referenced as
/// <see cref="ClientId"/> rather than through the tenant-scoping interface.
/// </para>
/// </summary>
public sealed class TenantNavigation : AggregateRoot
{
    private TenantNavigation()
    {
        // EF Core materialization only.
    }

    private TenantNavigation(Guid clientId, Guid menuViewId)
    {
        ClientId = clientId;
        MenuViewId = menuViewId;
    }

    /// <summary>The tenant this assignment belongs to.</summary>
    public Guid ClientId { get; private set; }

    /// <summary>The menu view the client's users are shown.</summary>
    public Guid MenuViewId { get; private set; }

    /// <summary>The client's own arrangement, or null when it uses its view as shipped.</summary>
    public MenuCustomization? Customization { get; private set; }

    /// <summary>The version of the view the arrangement was made against; null without one.</summary>
    public int? BaseViewVersion { get; private set; }

    /// <summary>
    /// Counts the changes made to this client's menu. A save must quote the
    /// revision it was prepared from, so two administrators working on the same
    /// client cannot overwrite one another unnoticed.
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>The reason given for the most recent customization or reset.</summary>
    public string? ChangeReason { get; private set; }

    /// <summary>Puts a client on a view for the first time.</summary>
    public static TenantNavigation Assign(Guid clientId, MenuView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (clientId == Guid.Empty)
        {
            throw new DomainException("MNV-020", "A menu view is assigned to a client; none was given.");
        }

        var navigation = new TenantNavigation(clientId, view.Id);
        navigation.Raise(new ClientMenuViewAssigned(clientId, view.Id, view.Code));
        return navigation;
    }

    /// <summary>
    /// Moves the client to another view. Returns false, and records nothing, when
    /// the client is already on it. An arrangement made for the previous view does
    /// not carry over: it was built from that view's modules.
    /// </summary>
    public bool ChangeTo(MenuView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (MenuViewId == view.Id)
        {
            return false;
        }

        MenuViewId = view.Id;
        Customization = null;
        BaseViewVersion = null;
        ChangeReason = null;
        Revision++;
        Raise(new ClientMenuViewAssigned(ClientId, view.Id, view.Code));
        return true;
    }

    /// <summary>Replaces the client's arrangement of its menu with the one given.</summary>
    /// <param name="view">The view the client is on.</param>
    /// <param name="customization">The whole arrangement, as the client should see it.</param>
    /// <param name="reason">Why the menu is being changed.</param>
    /// <param name="expectedRevision">The revision the arrangement was prepared from.</param>
    public void Customize(MenuView view, MenuCustomization customization, string reason, int expectedRevision)
    {
        EnsureCurrent(view, expectedRevision);
        var validated = MenuCustomizationRules.Validate(view, customization);
        var recordedReason = MenuCustomizationRules.Reason(reason);

        Customization = validated;
        BaseViewVersion = view.Version;
        ChangeReason = recordedReason;
        Revision++;
        Raise(new ClientMenuCustomized(ClientId, view.Code, Revision, ChangeReason));
    }

    /// <summary>Discards the client's own arrangement so that it follows its view again.</summary>
    public void ResetToView(MenuView view, string reason, int expectedRevision)
    {
        EnsureCurrent(view, expectedRevision);
        if (Customization is null)
        {
            throw new DomainException("MNV-038", "This client's menu has no customisation to reset.");
        }

        var recordedReason = MenuCustomizationRules.Reason(reason);

        Customization = null;
        BaseViewVersion = null;
        ChangeReason = recordedReason;
        Revision++;
        Raise(new ClientMenuReset(ClientId, view.Code, Revision, ChangeReason));
    }

    private void EnsureCurrent(MenuView view, int expectedRevision)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (view.Id != MenuViewId)
        {
            throw new DomainException("MNV-037", "The arrangement was prepared for a view this client is not on.");
        }

        if (expectedRevision != Revision)
        {
            throw new DomainException("MNV-409",
                "This client's menu was changed by someone else since it was opened. Reload it and apply the change again.");
        }
    }
}
