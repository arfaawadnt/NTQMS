using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace NT.QAMS.WebApi.FunctionalTests;

/// <summary>
/// URS-159…163 over the real pipeline: a client's menu follows the view the
/// platform administrator assigns and the arrangement saved for that client, a
/// tenant user can read only their own menu, and a refused change leaves the
/// menu as it was.
/// </summary>
public sealed class MenuViewEndpointTests(QamsWebAppFactory factory)
    : IClassFixture<QamsWebAppFactory>
{
    private const string TenantAdminPassword = "Menu-Admin-1!";

    private readonly HttpClient _anonymous = factory.CreateClient();

    private sealed record AuthResponse(string accessToken);

    private async Task<HttpClient> SignedInAsync(object credentials)
    {
        var login = await _anonymous.PostAsJsonAsync("/api/auth/login", credentials);
        login.EnsureSuccessStatusCode();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await login.Content.ReadFromJsonAsync<AuthResponse>())!.accessToken);
        return client;
    }

    private Task<HttpClient> PlatformAdminAsync() => SignedInAsync(new
    {
        email = QamsWebAppFactory.PlatformAdminEmail,
        password = QamsWebAppFactory.PlatformAdminPassword,
    });

    /// <summary>Provisions a client and returns its id with a client signed in as its administrator.</summary>
    private async Task<(Guid ClientId, HttpClient TenantAdmin)> ProvisionAsync(HttpClient platform, string? menuViewCode)
    {
        var slug = $"menu-{Guid.NewGuid():N}"[..18];
        (await platform.PostAsJsonAsync("/api/tenants", new
        {
            identifier = slug,
            name = "Menu Lab",
            adminEmail = $"admin@{slug}.test",
            adminDisplayName = "Tenant Admin",
            adminPassword = TenantAdminPassword,
            menuViewCode,
        })).EnsureSuccessStatusCode();

        var tenants = await platform.GetFromJsonAsync<JsonElement>("/api/tenants");
        var clientId = tenants.EnumerateArray()
            .Single(t => t.GetProperty("identifier").GetString() == slug)
            .GetProperty("id").GetGuid();
        var tenantAdmin = await SignedInAsync(new
        {
            tenantIdentifier = slug,
            email = $"admin@{slug}.test",
            password = TenantAdminPassword,
        });
        return (clientId, tenantAdmin);
    }

    private static List<string> PagesOf(JsonElement menu) => menu.GetProperty("groups").EnumerateArray()
        .SelectMany(g => g.GetProperty("items").EnumerateArray())
        .Select(i => i.GetProperty("page").GetString()!)
        .ToList();

    /// <summary>The designer's current arrangement as a save request that additionally hides <paramref name="page"/>.</summary>
    private static object SaveHiding(JsonElement designer, string page, int revision) => new
    {
        groups = designer.GetProperty("groups").EnumerateArray().Select(g => new
        {
            key = g.GetProperty("key").GetString(),
            label = (object?)null,
            items = g.GetProperty("items").EnumerateArray()
                .Select(i => i.GetProperty("page").GetString())
                .Where(p => p != page)
                .Select(p => new { page = p, label = (object?)null }),
        }),
        hidden = new[] { page },
        reason = "Requested by the client quality manager.",
        revision,
    };

    [Fact]
    public async Task The_menu_needs_a_signed_in_user()
    {
        (await _anonymous.GetAsync("/api/navigation")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_tenant_user_cannot_list_views_or_change_any_clients_menu()
    {
        var platform = await PlatformAdminAsync();
        var (clientId, tenantAdmin) = await ProvisionAsync(platform, menuViewCode: null);
        var designer = await platform.GetFromJsonAsync<JsonElement>($"/api/tenants/{clientId}/navigation");

        (await tenantAdmin.GetAsync("/api/platform/menu-views")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await tenantAdmin.PutAsJsonAsync($"/api/tenants/{clientId}/menu-view", new { menuViewCode = "iso" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await tenantAdmin.GetAsync($"/api/tenants/{clientId}/navigation")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await tenantAdmin.PutAsJsonAsync($"/api/tenants/{clientId}/navigation", SaveHiding(designer, "fmea", 0)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await tenantAdmin.PostAsJsonAsync($"/api/tenants/{clientId}/navigation/reset", new { reason = "Back to standard.", revision = 0 }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var menu = await tenantAdmin.GetFromJsonAsync<JsonElement>("/api/navigation");
        menu.GetProperty("viewCode").GetString().Should().Be("nt-standard", "a refused change leaves the menu as it was");
        PagesOf(menu).Should().Contain("fmea");
    }

    [Fact]
    public async Task A_client_follows_the_view_it_is_provisioned_on_and_the_view_it_is_moved_to()
    {
        var platform = await PlatformAdminAsync();
        var (clientId, tenantAdmin) = await ProvisionAsync(platform, menuViewCode: "who");

        var who = await tenantAdmin.GetFromJsonAsync<JsonElement>("/api/navigation");
        who.GetProperty("viewCode").GetString().Should().Be("who");
        PagesOf(who).Should().NotContain("incidents", "the WHO view leaves the hospital incident page out");

        (await platform.PutAsJsonAsync($"/api/tenants/{clientId}/menu-view", new { menuViewCode = "gahar" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var gahar = await tenantAdmin.GetFromJsonAsync<JsonElement>("/api/navigation");
        gahar.GetProperty("viewCode").GetString().Should().Be("gahar");
        PagesOf(gahar).Should().Contain("incidents");

        var unknown = await platform.PutAsJsonAsync($"/api/tenants/{clientId}/menu-view", new { menuViewCode = "no-such-view" });
        unknown.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await unknown.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("MNV-021");
    }

    [Fact]
    public async Task A_saved_arrangement_changes_one_clients_menu_until_it_is_reset()
    {
        var platform = await PlatformAdminAsync();
        var (clientId, tenantAdmin) = await ProvisionAsync(platform, menuViewCode: null);
        var (_, otherTenantAdmin) = await ProvisionAsync(platform, menuViewCode: null);
        var designer = await platform.GetFromJsonAsync<JsonElement>($"/api/tenants/{clientId}/navigation");
        designer.GetProperty("revision").GetInt32().Should().Be(0);

        (await platform.PutAsJsonAsync($"/api/tenants/{clientId}/navigation", SaveHiding(designer, "fmea", 0)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        PagesOf(await tenantAdmin.GetFromJsonAsync<JsonElement>("/api/navigation")).Should().NotContain("fmea");
        PagesOf(await otherTenantAdmin.GetFromJsonAsync<JsonElement>("/api/navigation")).Should().Contain("fmea");

        var stale = await platform.PutAsJsonAsync($"/api/tenants/{clientId}/navigation", SaveHiding(designer, "risks", 0));
        stale.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await stale.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("MNV-409");

        var lockout = await platform.PutAsJsonAsync($"/api/tenants/{clientId}/navigation", SaveHiding(designer, "users", 1));
        lockout.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await lockout.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("MNV-033");

        (await platform.PostAsJsonAsync($"/api/tenants/{clientId}/navigation/reset", new { reason = "", revision = 1 }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        PagesOf(await tenantAdmin.GetFromJsonAsync<JsonElement>("/api/navigation"))
            .Should().NotContain("fmea").And.Contain("risks").And.Contain("users");

        (await platform.PostAsJsonAsync($"/api/tenants/{clientId}/navigation/reset", new { reason = "Client asked for the standard menu back.", revision = 1 }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        PagesOf(await tenantAdmin.GetFromJsonAsync<JsonElement>("/api/navigation")).Should().Contain("fmea");
    }
}
