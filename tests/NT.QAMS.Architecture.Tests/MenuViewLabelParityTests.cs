using System.Text.RegularExpressions;
using FluentAssertions;
using NT.QAMS.Domain.Navigation;
using Xunit;

namespace NT.QAMS.Architecture.Tests;

/// <summary>
/// A shipped menu view names its modules and renamed pages through i18n keys the
/// SPA resolves. A key the SPA lacks would be drawn as raw key text in a client's
/// sidebar, so every key a view uses must exist there in English, Arabic and French.
/// </summary>
public class MenuViewLabelParityTests
{
    private static readonly Regex Entry = new(
        @"^\s*'(?<key>[^']+)':\s*\{\s*en:\s*(?<en>'(?:[^'\\]|\\.)*'|""[^""]*""),\s*ar:\s*(?<ar>'(?:[^'\\]|\\.)*'|""[^""]*""),\s*fr:\s*(?<fr>'(?:[^'\\]|\\.)*'|""[^""]*"")\s*\}",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    private static IReadOnlyDictionary<string, (string En, string Ar, string Fr)> Dictionary()
    {
        var path = Path.Combine(
            PageCatalogueParityTests.RepositoryRoot(), "frontend", "src", "app", "core", "i18n.service.ts");
        var entries = new Dictionary<string, (string, string, string)>(StringComparer.Ordinal);
        foreach (Match match in Entry.Matches(File.ReadAllText(path)))
        {
            entries[match.Groups["key"].Value] =
                (match.Groups["en"].Value, match.Groups["ar"].Value, match.Groups["fr"].Value);
        }

        return entries;
    }

    [Fact]
    public void Every_label_key_a_shipped_view_uses_is_translated_in_all_three_languages()
    {
        var dictionary = Dictionary();
        dictionary.Should().NotBeEmpty("the scan itself must be alive");

        var used = SystemMenuViewCatalog.All
            .SelectMany(view => view.Groups)
            .SelectMany(group => (group.PageLabelKeys?.Values ?? []).Append(group.LabelKey))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        used.Should().Contain(key => key.StartsWith("menu.", StringComparison.Ordinal));

        const int emptyLiteral = 2; // just the two quotes
        var missing = used
            .Where(key => !dictionary.TryGetValue(key, out var text)
                || text.En.Length <= emptyLiteral || text.Ar.Length <= emptyLiteral || text.Fr.Length <= emptyLiteral)
            .ToList();

        missing.Should().BeEmpty("a missing key shows as raw text in the client's sidebar. Missing:\n{0}",
            string.Join("\n", missing));
    }
}
