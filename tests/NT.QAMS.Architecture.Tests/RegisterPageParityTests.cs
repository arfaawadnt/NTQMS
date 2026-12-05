using System.Text.RegularExpressions;
using FluentAssertions;
using NT.QAMS.Domain.Navigation;
using NT.QAMS.Domain.Registers;
using Xunit;

namespace NT.QAMS.Architecture.Tests;

/// <summary>
/// Every shipped register is a page a menu view can place, and the page carries
/// the register's own name. The register list lives in the Registers module and
/// the page list in Navigation, so nothing but this test keeps them in step: a
/// register without a page would be unreachable from any menu, and a page whose
/// name drifted from the register would show one name in the sidebar and another
/// on the screen.
/// </summary>
public partial class RegisterPageParityTests
{
    private const string PagePrefix = "reg-";
    private const string OverviewPage = "registers";

    [GeneratedRegex(
        @"^\s*'(?<key>[^']+)':\s*\{\s*en:\s*'(?<en>(?:[^'\\]|\\.)*)',\s*ar:\s*'(?<ar>(?:[^'\\]|\\.)*)',\s*fr:\s*'(?<fr>(?:[^'\\]|\\.)*)'\s*\}",
        RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex DictionaryEntry();

    private static IReadOnlyDictionary<string, RegisterText> SpaDictionary()
    {
        var path = Path.Combine(
            PageCatalogueParityTests.RepositoryRoot(), "frontend", "src", "app", "core", "i18n.service.ts");
        return DictionaryEntry().Matches(File.ReadAllText(path))
            .GroupBy(m => m.Groups["key"].Value, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => new RegisterText(Unescape(g.Last().Groups["en"].Value), Unescape(g.Last().Groups["ar"].Value), Unescape(g.Last().Groups["fr"].Value)),
                StringComparer.Ordinal);
    }

    private static string Unescape(string literal) => literal.Replace(@"\'", "'", StringComparison.Ordinal);

    [Fact]
    public void Every_shipped_register_has_a_page_in_the_registers_module_and_every_register_page_has_a_register()
    {
        var registerPages = PageCatalog.Pages
            .Where(p => p.Key.StartsWith(PagePrefix, StringComparison.Ordinal))
            .ToList();

        registerPages.Select(p => p.Key[PagePrefix.Length..])
            .Should().Equal(SystemRegisterCatalog.All.Select(r => r.Code), "one page per register, in the register order");
        registerPages.Should().OnlyContain(p => p.StandardGroup == PageCatalog.GroupRegisters);
        PageCatalog.Find(OverviewPage)!.RequiredPermission.Should().Be("registers.view");

        // A confidential register's page is offered only to a role with access to confidential registers.
        foreach (var register in SystemRegisterCatalog.All)
        {
            PageCatalog.Find(PagePrefix + register.Code)!.RequiredPermission.Should().Be(
                register.Spec.Confidential ? "confidential-registers.view" : "registers.view", "register {0}", register.Code);
        }
    }

    [Fact]
    public void A_register_page_is_named_as_its_register_in_all_three_languages()
    {
        var dictionary = SpaDictionary();
        dictionary.Should().NotBeEmpty("the scan itself must be alive");

        foreach (var register in SystemRegisterCatalog.All)
        {
            var page = PageCatalog.Find(PagePrefix + register.Code)!;

            dictionary.Should().ContainKey(page.LabelKey);
            dictionary[page.LabelKey].Should().Be(register.Spec.Name, "page {0} must carry the register's own name", page.Key);
        }
    }

    [Fact]
    public void Each_framework_view_offers_the_registers_tagged_for_it_and_leaves_out_the_others()
    {
        foreach (var view in SystemMenuViewCatalog.All.Where(v => v.Code != StandardMenuView.Code))
        {
            var placed = view.Groups.SelectMany(g => g.Pages).ToHashSet(StringComparer.Ordinal);

            foreach (var register in SystemRegisterCatalog.All)
            {
                var forThisView = register.Spec.Frameworks.Count == 0 || register.Spec.Frameworks.Contains(view.Code);
                var page = PagePrefix + register.Code;

                placed.Contains(page).Should().Be(forThisView, "view {0}, register {1}", view.Code, register.Code);
                view.Hidden.Contains(page).Should().Be(!forThisView, "view {0}, register {1}", view.Code, register.Code);
            }

            placed.Should().Contain(OverviewPage);
        }
    }
}
