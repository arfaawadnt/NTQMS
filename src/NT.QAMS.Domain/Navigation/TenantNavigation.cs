using NT.QAMS.SharedKernel.Primitives;

namespace NT.QAMS.Domain.Navigation;

/// <summary>A client was put on a menu view, at provisioning or by a later change.</summary>
public sealed record ClientMenuViewAssigned(Guid ClientId, Guid MenuViewId, string MenuViewCode) : DomainEvent;

/// <summary>
/// Control-plane aggregate: which menu view a client is on. One row per client;
/// a client without a row is on the NT Standard view.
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
    /// the client is already on it.
    /// </summary>
    public bool ChangeTo(MenuView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (MenuViewId == view.Id)
        {
            return false;
        }

        MenuViewId = view.Id;
        Raise(new ClientMenuViewAssigned(ClientId, view.Id, view.Code));
        return true;
    }
}
