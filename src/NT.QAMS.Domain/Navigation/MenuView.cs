using NT.QAMS.SharedKernel.Primitives;

namespace NT.QAMS.Domain.Navigation;

/// <summary>One module (sidebar group) of a menu view and the pages it holds, in order.</summary>
/// <param name="Key">Group identifier, unique within the view.</param>
/// <param name="LabelKey">i18n key of the group's name.</param>
/// <param name="Pages">Keys from <see cref="PageCatalog"/>, in display order.</param>
/// <param name="PageLabelKeys">
/// For the pages this view names differently: page key to the i18n key of the
/// view's own name. A page not listed keeps its built-in name.
/// </param>
public sealed record MenuViewGroup(
    string Key,
    string LabelKey,
    IReadOnlyList<string> Pages,
    IReadOnlyDictionary<string, string>? PageLabelKeys = null);

/// <summary>
/// Control-plane aggregate: a named arrangement of the application's pages into
/// modules. NOT tenant-scoped — a view is a template the platform maintains and
/// assigns to clients, so it lives in the saas schema outside RLS, like
/// <see cref="Tenancy.Tenant"/>.
/// <para>
/// A view is presentation only. It decides where a page sits and whether it is
/// offered; it grants nothing. A page left out of a view is hidden from the menu,
/// not protected — permissions remain the only access control.
/// </para>
/// <para>
/// The invariants keep a view renderable by any build that can read it: every
/// page it names exists in <see cref="PageCatalog"/>, and no page appears twice.
/// </para>
/// </summary>
public sealed class MenuView : AggregateRoot
{
    public const int MaxCodeLength = 50;
    public const int MaxNameLength = 100;
    public const int MaxGroupKeyLength = 50;
    public const int MaxLabelKeyLength = 100;

    private static readonly IReadOnlyDictionary<string, string> EmptyLabelKeys =
        new Dictionary<string, string>(StringComparer.Ordinal);

    private MenuView()
    {
        // EF Core materialization only.
        Code = null!;
        Name = null!;
        Groups = null!;
    }

    private MenuView(string code, string name, bool isSystem, IReadOnlyList<MenuViewGroup> groups)
    {
        Code = code;
        Name = name;
        IsSystem = isSystem;
        Groups = groups;
        Version = 1;
    }

    /// <summary>Stable lower-case identifier, unique across views (e.g. <c>nt-standard</c>).</summary>
    public string Code { get; private set; }

    /// <summary>Display name shown to platform administrators.</summary>
    public string Name { get; private set; }

    /// <summary>
    /// True for the views the platform ships. Their content is defined in code and
    /// re-synchronised at startup, so a newly released page reaches them without a
    /// data fix.
    /// </summary>
    public bool IsSystem { get; private set; }

    /// <summary>Incremented every time the arrangement changes.</summary>
    public int Version { get; private set; }

    /// <summary>The modules of this view, in sidebar order.</summary>
    public IReadOnlyList<MenuViewGroup> Groups { get; private set; }

    /// <summary>Factory for a view the platform ships with the product.</summary>
    public static MenuView CreateSystem(string code, string name, IReadOnlyList<MenuViewGroup> groups) =>
        new(NormalizeCode(code), NormalizeName(name), isSystem: true, Validate(groups));

    /// <summary>
    /// Brings a system view in line with its code definition. Returns false, and
    /// leaves the version alone, when nothing differs — so an unchanged build
    /// restarting does not look like a menu change.
    /// </summary>
    public bool SynchronizeWith(string name, IReadOnlyList<MenuViewGroup> groups)
    {
        if (!IsSystem)
        {
            throw new DomainException("MNV-010", "Only a system menu view is synchronised from its code definition.");
        }

        var normalizedName = NormalizeName(name);
        var validated = Validate(groups);
        if (Name == normalizedName && SameArrangement(Groups, validated))
        {
            return false;
        }

        Name = normalizedName;
        Groups = validated;
        Version++;
        return true;
    }

    private static string NormalizeCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new DomainException("MNV-001", "Menu view code is required.");
        }

        var normalized = code.Trim().ToLowerInvariant();
        if (normalized.Length > MaxCodeLength)
        {
            throw new DomainException("MNV-002", $"Menu view code must not exceed {MaxCodeLength} characters.");
        }

        return normalized;
    }

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("MNV-003", "Menu view name is required.");
        }

        var normalized = name.Trim();
        if (normalized.Length > MaxNameLength)
        {
            throw new DomainException("MNV-004", $"Menu view name must not exceed {MaxNameLength} characters.");
        }

        return normalized;
    }

    private static IReadOnlyList<MenuViewGroup> Validate(IReadOnlyList<MenuViewGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        if (groups.Count == 0)
        {
            throw new DomainException("MNV-005", "A menu view needs at least one module.");
        }

        var groupKeys = new HashSet<string>(StringComparer.Ordinal);
        var placed = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<MenuViewGroup>(groups.Count);

        foreach (var group in groups)
        {
            if (string.IsNullOrWhiteSpace(group.Key) || group.Key.Length > MaxGroupKeyLength
                || string.IsNullOrWhiteSpace(group.LabelKey) || group.LabelKey.Length > MaxLabelKeyLength)
            {
                throw new DomainException("MNV-006",
                    "Every module of a menu view needs a key and a name key within the permitted length.");
            }

            if (!groupKeys.Add(group.Key))
            {
                throw new DomainException("MNV-007", $"Module '{group.Key}' appears more than once in the menu view.");
            }

            foreach (var page in group.Pages)
            {
                if (!PageCatalog.IsKnown(page))
                {
                    throw new DomainException("MNV-008", $"'{page}' is not a page this application has.");
                }

                if (!placed.Add(page))
                {
                    throw new DomainException("MNV-009", $"Page '{page}' is placed more than once in the menu view.");
                }
            }

            var labelKeys = group.PageLabelKeys ?? EmptyLabelKeys;
            if (labelKeys.Any(label => !group.Pages.Contains(label.Key)
                    || string.IsNullOrWhiteSpace(label.Value) || label.Value.Length > MaxLabelKeyLength))
            {
                throw new DomainException("MNV-011",
                    $"Module '{group.Key}' renames a page it does not hold, or with a name key outside the permitted length.");
            }

            result.Add(new MenuViewGroup(
                group.Key,
                group.LabelKey,
                group.Pages.ToArray(),
                labelKeys.ToDictionary(label => label.Key, label => label.Value, StringComparer.Ordinal)));
        }

        return result;
    }

    private static bool SameArrangement(IReadOnlyList<MenuViewGroup> left, IReadOnlyList<MenuViewGroup> right) =>
        left.Count == right.Count
        && left.Zip(right).All(pair =>
            pair.First.Key == pair.Second.Key
            && pair.First.LabelKey == pair.Second.LabelKey
            && pair.First.Pages.SequenceEqual(pair.Second.Pages, StringComparer.Ordinal)
            && SameLabelKeys(pair.First.PageLabelKeys ?? EmptyLabelKeys, pair.Second.PageLabelKeys ?? EmptyLabelKeys));

    private static bool SameLabelKeys(
        IReadOnlyDictionary<string, string> left, IReadOnlyDictionary<string, string> right) =>
        left.Count == right.Count
        && left.All(label => right.TryGetValue(label.Key, out var other) && other == label.Value);
}

/// <summary>
/// The NT Standard view: the arrangement every client had before menu views
/// existed, derived from <see cref="PageCatalog"/> so the two cannot disagree.
/// It is the view a client sees until another is assigned.
/// </summary>
public static class StandardMenuView
{
    public const string Code = "nt-standard";
    public const string Name = "NT Standard";

    /// <summary>The standard modules with their pages, in catalogue order; empty modules are omitted.</summary>
    public static IReadOnlyList<MenuViewGroup> Groups() =>
        PageCatalog.StandardGroups
            .Select(group => new MenuViewGroup(
                group.Key,
                group.LabelKey,
                PageCatalog.Pages.Where(p => p.StandardGroup == group.Key).Select(p => p.Key).ToArray()))
            .Where(group => group.Pages.Count > 0)
            .ToArray();
}
