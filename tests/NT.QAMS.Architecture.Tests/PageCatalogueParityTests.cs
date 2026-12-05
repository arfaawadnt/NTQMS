using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using FluentAssertions;
using NT.QAMS.Domain.Navigation;
using Xunit;

namespace NT.QAMS.Architecture.Tests;

/// <summary>
/// The page catalogue exists twice by necessity: the server owns page keys,
/// names, standard grouping and the permission each page needs; the SPA mirrors
/// them and adds the route and icon. A menu view is only as reliable as the
/// agreement between the two, so this gate reads the SPA file and fails the build
/// when they drift — a page added on one side only, a renamed key, a different
/// permission, or a different order.
/// </summary>
public partial class PageCatalogueParityTests
{
    private const string SpaCatalogue = "frontend/src/app/core/page-catalogue.ts";

    [GeneratedRegex(
        @"\{\s*page:\s*'(?<page>[^']+)',\s*path:\s*'(?<path>[^']+)',\s*icon:\s*'[^']+',\s*label:\s*'(?<label>[^']+)',\s*group:\s*'(?<group>[^']+)'(?:,\s*permission:\s*'(?<permission>[^']+)')?\s*\}")]
    private static partial Regex PageEntry();

    [GeneratedRegex(@"\{\s*key:\s*'(?<key>[^']+)',\s*label:\s*'(?<label>[^']+)'\s*\}")]
    private static partial Regex GroupEntry();

    [Fact]
    public void The_spa_page_catalogue_mirrors_the_server_catalogue_entry_for_entry()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(), SpaCatalogue));

        var spaPages = PageEntry().Matches(source)
            .Select(m => new PageDefinition(
                m.Groups["page"].Value,
                m.Groups["label"].Value,
                m.Groups["group"].Value,
                m.Groups["permission"].Success ? m.Groups["permission"].Value : null))
            .ToList();

        spaPages.Should().Equal(PageCatalog.Pages,
            "core/page-catalogue.ts must list the same pages, names, groups and permissions, in the same order, as PageCatalog");
    }

    [Fact]
    public void The_spa_standard_groups_mirror_the_server_groups()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(), SpaCatalogue));

        var spaGroups = GroupEntry().Matches(source)
            .Select(m => new PageGroupDefinition(m.Groups["key"].Value, m.Groups["label"].Value))
            .ToList();

        spaGroups.Should().Equal(PageCatalog.StandardGroups);
    }

    [Fact]
    public void Every_spa_page_links_to_a_distinct_route()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(), SpaCatalogue));

        PageEntry().Matches(source).Select(m => m.Groups["path"].Value).Should().OnlyHaveUniqueItems();
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;

    internal static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(ThisFile())!);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "NT.QAMS.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root (NT.QAMS.sln) not found.");
    }
}
