using System.Text.RegularExpressions;
using NT.QAMS.SharedKernel.Primitives;

namespace NT.QAMS.Domain.Navigation;

/// <summary>
/// A name written for one client, in up to three languages. English is the
/// fallback the SPA shows when the reader's language was left empty.
/// </summary>
public sealed record MenuLabel(string? En, string? Ar, string? Fr)
{
    public const int MaxLength = 100;

    /// <summary>Trimmed copy with blank languages as null; null when nothing was written at all.</summary>
    public MenuLabel? Normalized()
    {
        var label = new MenuLabel(Clean(En), Clean(Ar), Clean(Fr));
        return label.En is null && label.Ar is null && label.Fr is null ? null : label;
    }

    /// <summary>True when any language exceeds <see cref="MaxLength"/>.</summary>
    public bool IsTooLong() => new[] { En, Ar, Fr }.Any(text => text is { Length: > MaxLength });

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>A page placed in a client's own menu, with the client's name for it when it has one.</summary>
public sealed record CustomMenuItem(string Page, MenuLabel? Label = null);

/// <summary>
/// A module of a client's own menu. <paramref name="Label"/> is required for a
/// module the client's view does not have; a module taken from the view keeps
/// the view's name unless one is written here.
/// </summary>
public sealed record CustomMenuGroup(string Key, MenuLabel? Label, IReadOnlyList<CustomMenuItem> Items);

/// <summary>
/// One client's arrangement of its menu, replacing the arrangement of the view
/// it is on: the modules in order with their pages, and the pages deliberately
/// left out. It is stored whole, so what the platform saved is what the client
/// gets — except that a page a later release adds to the view still reaches the
/// client (see <see cref="MenuResolver"/>).
/// </summary>
public sealed record MenuCustomization(IReadOnlyList<CustomMenuGroup> Groups, IReadOnlyList<string> Hidden);

/// <summary>A page as it will be drawn: its definition, the i18n key of its name and any client-written name.</summary>
public sealed record ResolvedMenuItem(PageDefinition Page, string LabelKey, MenuLabel? Label);

/// <summary>A module as it will be drawn. <paramref name="LabelKey"/> is null for a module only this client has.</summary>
public sealed record ResolvedMenuGroup(
    string Key, string? LabelKey, MenuLabel? Label, IReadOnlyList<ResolvedMenuItem> Items);

/// <summary>A client's effective menu before role filtering: what is placed, and what is left out.</summary>
public sealed record ResolvedMenu(IReadOnlyList<ResolvedMenuGroup> Groups, IReadOnlyList<ResolvedMenuItem> Hidden);

/// <summary>
/// Works out a client's effective menu from the view it is on and its own
/// arrangement, if it has one. Pure — no I/O — so the user's menu and the
/// platform's designer are guaranteed to show the same thing.
/// </summary>
public static class MenuResolver
{
    /// <summary>
    /// With no customization the result is the view. With one, the client's
    /// arrangement wins, and then any page the view places that the client's
    /// arrangement neither places nor hides — a page released after the client was
    /// customised — is added to the module the view keeps it in, so a new page is
    /// never silently lost.
    /// </summary>
    public static ResolvedMenu Resolve(MenuView view, MenuCustomization? customization)
    {
        ArgumentNullException.ThrowIfNull(view);

        var viewLabelKeys = view.Groups
            .SelectMany(group => group.PageLabelKeys ?? new Dictionary<string, string>())
            .ToDictionary(label => label.Key, label => label.Value, StringComparer.Ordinal);

        ResolvedMenuItem? Item(string pageKey, MenuLabel? label) =>
            PageCatalog.Find(pageKey) is { } page
                ? new ResolvedMenuItem(page, viewLabelKeys.GetValueOrDefault(pageKey) ?? page.LabelKey, label)
                : null;

        var groups = customization is null
            ? view.Groups
                .Select(group => new ResolvedMenuGroup(
                    group.Key, group.LabelKey, null, group.Pages.Select(p => Item(p, null)).OfType<ResolvedMenuItem>().ToList()))
                .ToList()
            : Customized(view, customization, Item);

        var placed = groups.SelectMany(g => g.Items).Select(i => i.Page.Key).ToHashSet(StringComparer.Ordinal);
        var hidden = PageCatalog.Pages
            .Where(page => !placed.Contains(page.Key))
            .Select(page => Item(page.Key, null)!)
            .ToList();

        return new ResolvedMenu(groups, hidden);
    }

    private static List<ResolvedMenuGroup> Customized(
        MenuView view, MenuCustomization customization, Func<string, MenuLabel?, ResolvedMenuItem?> item)
    {
        var viewGroups = view.Groups.ToDictionary(g => g.Key, StringComparer.Ordinal);
        var groups = customization.Groups
            .Select(group => new ResolvedMenuGroup(
                group.Key,
                viewGroups.GetValueOrDefault(group.Key)?.LabelKey,
                group.Label,
                group.Items.Select(i => item(i.Page, i.Label)).OfType<ResolvedMenuItem>().ToList()))
            .ToList();

        var decided = customization.Groups.SelectMany(g => g.Items).Select(i => i.Page)
            .Concat(customization.Hidden)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var viewGroup in view.Groups)
        {
            var released = viewGroup.Pages
                .Where(page => !decided.Contains(page))
                .Select(page => item(page, null))
                .OfType<ResolvedMenuItem>()
                .ToList();
            if (released.Count == 0)
            {
                continue;
            }

            var index = groups.FindIndex(g => g.Key == viewGroup.Key);
            if (index >= 0)
            {
                groups[index] = groups[index] with { Items = [.. groups[index].Items, .. released] };
            }
            else
            {
                groups.Add(new ResolvedMenuGroup(viewGroup.Key, viewGroup.LabelKey, null, released));
            }
        }

        return groups;
    }
}

/// <summary>The rules a client's own arrangement must meet before it is stored.</summary>
public static partial class MenuCustomizationRules
{
    public const int MaxReasonLength = 500;

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,49}$", RegexOptions.CultureInvariant)]
    private static partial Regex GroupKey();

    /// <summary>
    /// Returns the arrangement in stored form (names trimmed, blanks dropped), or
    /// throws the rule it breaks. Checked against <paramref name="view"/> because a
    /// module the view has may go unnamed, while a new one may not.
    /// </summary>
    public static MenuCustomization Validate(MenuView view, MenuCustomization customization)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(customization);

        if (customization.Groups.Count == 0)
        {
            throw new DomainException("MNV-005", "A menu view needs at least one module.");
        }

        var viewGroupKeys = view.Groups.Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
        var groupKeys = new HashSet<string>(StringComparer.Ordinal);
        var placed = new HashSet<string>(StringComparer.Ordinal);
        var groups = new List<CustomMenuGroup>(customization.Groups.Count);

        foreach (var group in customization.Groups)
        {
            if (group.Key is null || !GroupKey().IsMatch(group.Key))
            {
                throw new DomainException("MNV-030",
                    "A module key is lower-case letters, digits and dashes, up to 50 characters.");
            }

            if (!groupKeys.Add(group.Key))
            {
                throw new DomainException("MNV-007", $"Module '{group.Key}' appears more than once in the menu view.");
            }

            var groupLabel = Label(group.Label);
            if (groupLabel?.En is null && !viewGroupKeys.Contains(group.Key))
            {
                throw new DomainException("MNV-031", "A new module needs a name, in English at least.");
            }

            var items = new List<CustomMenuItem>(group.Items.Count);
            foreach (var item in group.Items)
            {
                Place(item.Page, placed);
                items.Add(new CustomMenuItem(item.Page, Label(item.Label)));
            }

            groups.Add(new CustomMenuGroup(group.Key, groupLabel, items));
        }

        var hidden = customization.Hidden.Distinct(StringComparer.Ordinal).ToArray();
        foreach (var page in hidden)
        {
            if (!PageCatalog.IsKnown(page))
            {
                throw new DomainException("MNV-008", $"'{page}' is not a page this application has.");
            }

            if (placed.Contains(page))
            {
                throw new DomainException("MNV-032", $"Page '{page}' cannot be both placed and hidden.");
            }
        }

        var unplaced = PageCatalog.AlwaysOffered.Where(page => !placed.Contains(page)).ToList();
        if (unplaced.Count > 0)
        {
            throw new DomainException("MNV-033",
                $"These pages cannot be left out of a client's menu: {string.Join(", ", unplaced)}. "
                + "Without them the client could not administer its own users.");
        }

        return new MenuCustomization(groups, hidden);
    }

    /// <summary>The reason for a change to a client's menu: required, and short enough to store.</summary>
    public static string Reason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("MNV-034", "A reason is required to change a client's menu.");
        }

        var trimmed = reason.Trim();
        if (trimmed.Length > MaxReasonLength)
        {
            throw new DomainException("MNV-035", $"The reason must not exceed {MaxReasonLength} characters.");
        }

        return trimmed;
    }

    private static void Place(string page, HashSet<string> placed)
    {
        if (page is null || !PageCatalog.IsKnown(page))
        {
            throw new DomainException("MNV-008", $"'{page}' is not a page this application has.");
        }

        if (!placed.Add(page))
        {
            throw new DomainException("MNV-009", $"Page '{page}' is placed more than once in the menu view.");
        }
    }

    private static MenuLabel? Label(MenuLabel? label)
    {
        if (label is null)
        {
            return null;
        }

        var normalized = label.Normalized();
        if (normalized is not null && normalized.IsTooLong())
        {
            throw new DomainException("MNV-036", $"A name must not exceed {MenuLabel.MaxLength} characters.");
        }

        return normalized;
    }
}
