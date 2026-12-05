using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace NT.QAMS.WebApi.FunctionalTests;

/// <summary>
/// The register engine over the real pipeline: a client's users capture a record
/// in a shipped register and move it to closure, a closed record refuses change,
/// and the <c>registers</c> permissions decide who may read, write and close.
/// </summary>
public sealed class RegisterEndpointTests(QamsWebAppFactory factory)
    : IClassFixture<QamsWebAppFactory>
{
    private const string Lots = "/api/registers/reagent-lot-acceptance";
    private const string Password = "Reg-Lab-Pass-1!";

    private readonly HttpClient _anonymous = factory.CreateClient();

    private sealed record AuthResponse(string accessToken);

    private static object Lot(string title = "Glucose lot L-2291", string? expiry = "2027-06-30") => new
    {
        title,
        values = new Dictionary<string, string?>
        {
            ["reagent"] = "Glucose reagent",
            ["lot-number"] = "L-2291",
            ["expiry-date"] = expiry,
            ["received-date"] = "2026-12-01",
            ["verification"] = "lot-to-lot",
            ["result"] = "accepted",
        },
        ownerUserId = (Guid?)null,
        dueDate = (string?)null,
    };

    private async Task<HttpClient> SignedInAsync(object credentials)
    {
        var login = await _anonymous.PostAsJsonAsync("/api/auth/login", credentials);
        login.EnsureSuccessStatusCode();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await login.Content.ReadFromJsonAsync<AuthResponse>())!.accessToken);
        return client;
    }

    /// <summary>Provisions a client and returns its slug with a client signed in as its administrator.</summary>
    private async Task<(string Slug, HttpClient Admin)> ProvisionAsync()
    {
        var platform = await SignedInAsync(new
        {
            email = QamsWebAppFactory.PlatformAdminEmail,
            password = QamsWebAppFactory.PlatformAdminPassword,
        });
        var slug = $"reg-{Guid.NewGuid():N}"[..18];
        (await platform.PostAsJsonAsync("/api/tenants", new
        {
            identifier = slug,
            name = "Register Lab",
            adminEmail = $"admin@{slug}.test",
            adminDisplayName = "Tenant Admin",
            adminPassword = Password,
        })).EnsureSuccessStatusCode();

        return (slug, await SignedInAsync(new { tenantIdentifier = slug, email = $"admin@{slug}.test", password = Password }));
    }

    private async Task<HttpClient> UserInRoleAsync(string slug, HttpClient admin, string role)
    {
        var email = $"{role.ToLowerInvariant()}@{slug}.test";
        (await admin.PostAsJsonAsync("/api/users", new
        {
            email,
            displayName = role,
            role,
            initialPassword = Password,
        })).EnsureSuccessStatusCode();
        return await SignedInAsync(new { tenantIdentifier = slug, email, password = Password });
    }

    private static async Task<Guid> IdOf(HttpResponseMessage created)
    {
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<string?> CodeOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();

    [Fact]
    public async Task Registers_need_a_signed_in_user()
    {
        (await _anonymous.GetAsync("/api/registers")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_client_sees_the_shipped_registers_and_captures_a_record_to_closure()
    {
        var (_, admin) = await ProvisionAsync();

        var registers = await admin.GetFromJsonAsync<JsonElement>("/api/registers");
        registers.GetArrayLength().Should().Be(12);

        var definition = await admin.GetFromJsonAsync<JsonElement>(Lots);
        definition.GetProperty("refPrefix").GetString().Should().Be("RLA");
        definition.GetProperty("name").GetProperty("ar").GetString().Should().NotBeNullOrWhiteSpace();
        definition.GetProperty("stages").EnumerateArray().Select(s => s.GetProperty("key").GetString())
            .Should().Equal("open", "completed");

        var id = await IdOf(await admin.PostAsJsonAsync($"{Lots}/records", Lot()));

        var list = await admin.GetFromJsonAsync<JsonElement>($"{Lots}/records?status=Open");
        list.GetProperty("total").GetInt32().Should().Be(1);
        list.GetProperty("items")[0].GetProperty("recordRef").GetString().Should().StartWith("RLA-");
        list.GetProperty("items")[0].GetProperty("stageLabel").GetProperty("en").GetString().Should().Be("Open");

        (await admin.PutAsJsonAsync($"/api/register-records/{id}", Lot("Glucose lot L-2291 (second delivery)")))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.PostAsJsonAsync($"/api/register-records/{id}/close", new { comment = "Lot-to-lot acceptable" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/register-records/{id}");
        detail.GetProperty("status").GetString().Should().Be("Closed");
        detail.GetProperty("title").GetString().Should().Be("Glucose lot L-2291 (second delivery)");
        detail.GetProperty("values").GetProperty("lot-number").GetString().Should().Be("L-2291");
        detail.GetProperty("history").GetArrayLength().Should().Be(1);
        detail.GetProperty("definition").GetProperty("version").GetInt32().Should().Be(1);

        var edit = await admin.PutAsJsonAsync($"/api/register-records/{id}", Lot("Changed after closure"));
        edit.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CodeOf(edit)).Should().Be("REG-031");

        var summary = await admin.GetFromJsonAsync<JsonElement>("/api/registers");
        var lots = summary.EnumerateArray().Single(r => r.GetProperty("code").GetString() == "reagent-lot-acceptance");
        lots.GetProperty("openRecords").GetInt32().Should().Be(0);
        lots.GetProperty("totalRecords").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task A_record_that_does_not_fit_its_register_is_refused_with_the_reason()
    {
        var (_, admin) = await ProvisionAsync();

        var missing = await admin.PostAsJsonAsync($"{Lots}/records", Lot(expiry: null));
        missing.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CodeOf(missing)).Should().Be("REG-021");

        var badDate = await admin.PostAsJsonAsync($"{Lots}/records", Lot(expiry: "30/06/2027"));
        (await CodeOf(badDate)).Should().Be("REG-023");

        var unknown = await admin.PostAsJsonAsync("/api/registers/no-such-register/records", Lot());
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var voidWithoutReason = await admin.PostAsJsonAsync(
            $"/api/register-records/{await IdOf(await admin.PostAsJsonAsync($"{Lots}/records", Lot()))}/void", new { reason = "" });
        voidWithoutReason.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await admin.GetFromJsonAsync<JsonElement>($"{Lots}/records")).GetProperty("total").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task One_clients_records_are_invisible_to_another_client()
    {
        var (_, first) = await ProvisionAsync();
        var (_, second) = await ProvisionAsync();
        var id = await IdOf(await first.PostAsJsonAsync($"{Lots}/records", Lot()));

        (await second.GetFromJsonAsync<JsonElement>($"{Lots}/records")).GetProperty("total").GetInt32().Should().Be(0);
        (await second.GetAsync($"/api/register-records/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await second.PostAsJsonAsync($"/api/register-records/{id}/close", new { comment = (string?)null }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task The_register_permissions_decide_who_reads_writes_and_closes()
    {
        var (slug, admin) = await ProvisionAsync();
        var analyst = await UserInRoleAsync(slug, admin, "Analyst");
        var auditor = await UserInRoleAsync(slug, admin, "ExternalAuditor");

        // The analyst records the lot but does not approve it.
        var id = await IdOf(await analyst.PostAsJsonAsync($"{Lots}/records", Lot()));
        var analystClose = await analyst.PostAsJsonAsync($"/api/register-records/{id}/close", new { comment = (string?)null });
        analystClose.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await analyst.PostAsJsonAsync($"/api/register-records/{id}/void", new { reason = "Mistake" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // The external auditor reads and changes nothing.
        (await auditor.GetAsync("/api/registers")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await auditor.GetAsync($"/api/register-records/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        var auditorCreate = await auditor.PostAsJsonAsync($"{Lots}/records", Lot());
        auditorCreate.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await CodeOf(auditorCreate)).Should().StartWith("AUTHZ-");
        (await auditor.PutAsJsonAsync($"/api/register-records/{id}", Lot("Auditor edit")))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await admin.PostAsJsonAsync($"/api/register-records/{id}/close", new { comment = (string?)null }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.GetFromJsonAsync<JsonElement>($"/api/register-records/{id}")).GetProperty("title").GetString()
            .Should().Be("Glucose lot L-2291", "the refused edits changed nothing");
    }
}
