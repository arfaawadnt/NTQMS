using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace NT.QAMS.WebApi.FunctionalTests;

/// <summary>
/// Observation audits over the real pipeline: a client's users record audits, read
/// compliance by unit and month, void a wrong audit with a reason, and send a
/// month's figures to an indicator; the <c>observation-audits</c> permissions decide
/// who may do which.
/// </summary>
public sealed class ObservationAuditEndpointTests(QamsWebAppFactory factory)
    : IClassFixture<QamsWebAppFactory>
{
    private const string Audits = "/api/observation-audits";
    private const string Password = "Obs-Ward-Pass-1!";

    private readonly HttpClient _anonymous = factory.CreateClient();

    private sealed record AuthResponse(string accessToken);

    private static string Today => DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    private static object Audit(string unit, int opportunities, int compliant, string? observedOn = null) => new
    {
        toolCode = "hand-hygiene",
        unit,
        observedOn = observedOn ?? Today,
        counts = new[] { new { criterionKey = "before-patient", opportunities, compliant } },
        notes = (string?)null,
        departmentId = (Guid?)null,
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

    private async Task<(string Slug, HttpClient Admin)> ProvisionAsync()
    {
        var platform = await SignedInAsync(new
        {
            email = QamsWebAppFactory.PlatformAdminEmail,
            password = QamsWebAppFactory.PlatformAdminPassword,
        });
        var slug = $"obs-{Guid.NewGuid():N}"[..18];
        (await platform.PostAsJsonAsync("/api/tenants", new
        {
            identifier = slug,
            name = "Observation Hospital",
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
    public async Task Observation_audits_need_a_signed_in_user()
    {
        (await _anonymous.GetAsync(Audits)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _anonymous.GetAsync($"{Audits}/tools")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Audits_are_recorded_reported_by_unit_and_month_and_a_voided_one_leaves_the_figures()
    {
        var (_, admin) = await ProvisionAsync();

        var tools = await admin.GetFromJsonAsync<JsonElement>($"{Audits}/tools");
        tools.EnumerateArray().Select(t => t.GetProperty("code").GetString())
            .Should().Equal("hand-hygiene", "patient-identification", "ipc-compliance", "high-alert-medication", "consent");

        var kept = await IdOf(await admin.PostAsJsonAsync(Audits, Audit("ICU", 20, 15)));
        var wrong = await IdOf(await admin.PostAsJsonAsync(Audits, Audit("ICU", 20, 20)));
        await IdOf(await admin.PostAsJsonAsync(Audits, Audit("Ward 3", 10, 4)));

        var detail = await admin.GetFromJsonAsync<JsonElement>($"{Audits}/{kept}");
        detail.GetProperty("auditRef").GetString().Should().StartWith("OBS-");
        detail.GetProperty("compliancePercent").GetDecimal().Should().Be(75.0m);
        detail.GetProperty("observerName").GetString().Should().Be("Tenant Admin");

        var noReason = await admin.PostAsJsonAsync($"{Audits}/{wrong}/void", new { reason = " " });
        noReason.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync($"{Audits}/{wrong}/void", new { reason = "Entered twice" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var again = await admin.PostAsJsonAsync($"{Audits}/{wrong}/void", new { reason = "Entered twice" });
        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CodeOf(again)).Should().Be("OBS-011");

        var list = await admin.GetFromJsonAsync<JsonElement>($"{Audits}?toolCode=hand-hygiene&status=Recorded");
        list.GetProperty("total").GetInt32().Should().Be(2);

        var compliance = await admin.GetFromJsonAsync<JsonElement>($"{Audits}/compliance?toolCode=hand-hygiene");
        compliance.GetProperty("audits").GetInt32().Should().Be(2);
        compliance.GetProperty("opportunities").GetInt32().Should().Be(30);
        compliance.GetProperty("compliant").GetInt32().Should().Be(19);
        compliance.GetProperty("compliancePercent").GetDecimal().Should().Be(63.3m);
        compliance.GetProperty("byUnitAndMonth").EnumerateArray()
            .Select(r => (r.GetProperty("unit").GetString(), r.GetProperty("compliancePercent").GetDecimal()))
            .Should().Equal(("ICU", 75.0m), ("Ward 3", 40.0m));
    }

    [Fact]
    public async Task Impossible_counts_an_unknown_tool_and_a_missing_audit_are_refused()
    {
        var (_, admin) = await ProvisionAsync();

        var tooMany = await admin.PostAsJsonAsync(Audits, Audit("ICU", 5, 6));
        tooMany.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CodeOf(tooMany)).Should().Be("OBS-004");

        var future = await admin.PostAsJsonAsync(
            Audits, Audit("ICU", 5, 5, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3).ToString("yyyy-MM-dd")));
        (await CodeOf(future)).Should().Be("OBS-002");

        var unknown = await admin.GetAsync($"{Audits}/compliance?toolCode=no-such-tool");
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await admin.GetAsync($"{Audits}/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Permissions_decide_who_records_who_voids_and_who_only_reads()
    {
        var (slug, admin) = await ProvisionAsync();
        var analyst = await UserInRoleAsync(slug, admin, "Analyst");
        var auditor = await UserInRoleAsync(slug, admin, "ExternalAuditor");

        var id = await IdOf(await analyst.PostAsJsonAsync(Audits, Audit("ICU", 8, 6)));

        var analystVoid = await analyst.PostAsJsonAsync($"{Audits}/{id}/void", new { reason = "Mine" });
        analystVoid.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await CodeOf(analystVoid)).Should().StartWith("AUTHZ-");

        (await auditor.GetAsync($"{Audits}/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await auditor.GetAsync($"{Audits}/compliance?toolCode=hand-hygiene")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await auditor.PostAsJsonAsync(Audits, Audit("ICU", 8, 8))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_indicator_takes_the_month_from_the_audits_once()
    {
        var (_, admin) = await ProvisionAsync();
        await IdOf(await admin.PostAsJsonAsync(Audits, Audit("ICU", 20, 15)));
        await IdOf(await admin.PostAsJsonAsync(Audits, Audit("Ward 3", 30, 27)));

        var indicator = await IdOf(await admin.PostAsJsonAsync("/api/indicators", new
        {
            code = "HH-1",
            name = "Hand hygiene compliance",
            description = (string?)null,
            numerator = "Compliant opportunities",
            denominator = "Opportunities observed",
            unit = "%",
            rateFactor = 100,
            frequency = "Monthly",
            direction = "HigherIsBetter",
            inclusions = (string?)null,
            exclusions = (string?)null,
            dataSource = "Observation audits",
        }));

        var path = $"/api/indicators/{indicator}/measurements/from-observations";
        var body = new { toolCode = "hand-hygiene", period = Today, unit = (string?)null };
        (await admin.PostAsJsonAsync(path, body)).StatusCode.Should().Be(HttpStatusCode.OK);

        var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/indicators/{indicator}");
        var measurement = detail.GetProperty("measurements").EnumerateArray().Single();
        measurement.GetProperty("numerator").GetDecimal().Should().Be(42m);
        measurement.GetProperty("denominator").GetDecimal().Should().Be(50m);
        measurement.GetProperty("value").GetDecimal().Should().Be(84m);

        var twice = await admin.PostAsJsonAsync(path, body);
        (await CodeOf(twice)).Should().Be("IND-016", "one governed number per period");

        var noAudits = await admin.PostAsJsonAsync(path, body with { toolCode = "consent" });
        (await CodeOf(noAudits)).Should().Be("IND-021");
    }
}
