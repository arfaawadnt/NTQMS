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
        registers.GetArrayLength().Should().Be(19, "the administrator also sees the confidential registers");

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

    [Fact]
    public async Task Confidential_registers_are_open_to_the_administrator_and_closed_to_an_analyst()
    {
        var (slug, admin) = await ProvisionAsync();
        var analyst = await UserInRoleAsync(slug, admin, "Analyst");
        const string appraisals = "/api/registers/performance-appraisals";
        var appraisal = new
        {
            title = "Appraisal 2026",
            values = new Dictionary<string, string?>
            {
                ["staff-member"] = "A. Analyst",
                ["period-from"] = "2026-01-01",
                ["period-to"] = "2026-12-31",
                ["appraiser"] = "Lab Director",
                ["rating"] = "meets",
            },
            ownerUserId = (Guid?)null,
            dueDate = (string?)null,
        };
        var id = await IdOf(await admin.PostAsJsonAsync($"{appraisals}/records", appraisal));

        var offered = await analyst.GetFromJsonAsync<JsonElement>("/api/registers");
        offered.EnumerateArray().Select(r => r.GetProperty("code").GetString())
            .Should().NotContain(["performance-appraisals", "staffing-plans", "budget-reviews"]).And.HaveCount(16);

        foreach (var attempt in new Func<Task<HttpResponseMessage>>[]
        {
            () => analyst.GetAsync(appraisals),
            () => analyst.GetAsync($"{appraisals}/records"),
            () => analyst.GetAsync($"/api/register-records/{id}"),
            () => analyst.PostAsJsonAsync($"{appraisals}/records", appraisal),
            () => analyst.PutAsJsonAsync($"/api/register-records/{id}", appraisal),
        })
        {
            var response = await attempt();
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await CodeOf(response)).Should().Be("AUTHZ-016");
        }
    }

    [Fact]
    public async Task Evidence_and_a_nonconformance_are_attached_to_an_open_record_over_http()
    {
        var (_, admin) = await ProvisionAsync();
        var id = await IdOf(await admin.PostAsJsonAsync($"{Lots}/records", Lot()));

        using var upload = new MultipartFormDataContent();
        var pdf = new ByteArrayContent("%PDF-1.4\n% register evidence\n"u8.ToArray());
        pdf.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        upload.Add(pdf, "file", "certificate.pdf");
        var stored = await admin.PostAsync("/api/files", upload);
        stored.StatusCode.Should().Be(HttpStatusCode.Created);
        var fileId = (await stored.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var attached = await admin.PostAsJsonAsync($"/api/register-records/{id}/evidence", new { fileId });
        attached.StatusCode.Should().Be(HttpStatusCode.OK);
        var evidenceId = (await attached.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("evidenceId").GetGuid();
        (await CodeOf(await admin.PostAsJsonAsync($"/api/register-records/{id}/evidence", new { fileId }))).Should().Be("REG-043");

        (await admin.PostAsJsonAsync("/api/nonconformances", new
        {
            title = "Rejected reagent lot",
            description = "Lot failed the lot-to-lot comparison.",
            severity = 3,
            likelihood = 2,
            sourceType = "Internal",
        })).EnsureSuccessStatusCode();
        var ncRef = (await admin.GetFromJsonAsync<JsonElement>("/api/nonconformances"))
            .GetProperty("items")[0].GetProperty("ncRef").GetString()!;

        (await admin.PutAsJsonAsync($"/api/register-records/{id}/nonconformance", new { ncRef }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await CodeOf(await admin.PutAsJsonAsync($"/api/register-records/{id}/nonconformance", new { ncRef = "NC-0000-0000" })))
            .Should().Be("REG-048");

        var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/register-records/{id}");
        detail.GetProperty("evidence")[0].GetProperty("fileName").GetString().Should().Be("certificate.pdf");
        detail.GetProperty("linkedNcRef").GetString().Should().Be(ncRef);

        // Detaching is a DELETE, so it needs a reason for change.
        (await admin.DeleteAsync($"/api/register-records/{id}/evidence/{evidenceId}")).IsSuccessStatusCode.Should().BeFalse();
        using var remove = new HttpRequestMessage(HttpMethod.Delete, $"/api/register-records/{id}/evidence/{evidenceId}");
        remove.Headers.Add("X-Change-Reason", "Wrong certificate attached.");
        (await admin.SendAsync(remove)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await admin.GetFromJsonAsync<JsonElement>($"/api/register-records/{id}")).GetProperty("evidence").GetArrayLength()
            .Should().Be(0);
        (await admin.GetAsync($"/api/files/{fileId}")).StatusCode.Should().Be(HttpStatusCode.OK, "the stored file is kept");
    }

    [Fact]
    public async Task A_follow_up_record_is_raised_against_a_real_instrument_and_listed_on_its_page()
    {
        const string impacts = "/api/registers/oot-impact-assessments";
        var (_, admin) = await ProvisionAsync();
        var created = await admin.PostAsJsonAsync("/api/equipment", new
        {
            name = "Analytical balance", serialNumber = "SN-7781", location = (string?)null,
            calibrationIntervalDays = 365, gracePeriodDays = 30, branchId = (Guid?)null, departmentId = (Guid?)null,
        });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var equipmentId = await IdOf(created);

        object Impact(Guid? sourceId) => new
        {
            title = "Balance found out of tolerance",
            values = new Dictionary<string, string?>
            {
                ["event-date"] = "2026-12-05",
                ["failure"] = "Check weight outside limits",
                ["results-affected"] = "Weighings since 1 December",
                ["patient-impact"] = "possible",
                ["action"] = "Withdrawn and recalibrated",
            },
            ownerUserId = (Guid?)null,
            dueDate = (string?)null,
            sourceId,
        };

        (await admin.GetFromJsonAsync<JsonElement>(impacts)).GetProperty("source").GetString().Should().Be("Equipment");
        var options = await admin.GetFromJsonAsync<JsonElement>($"{impacts}/sources?search=balance");
        options.GetArrayLength().Should().Be(1);
        options[0].GetProperty("id").GetGuid().Should().Be(equipmentId);
        var label = options[0].GetProperty("label").GetString()!;
        label.Should().EndWith("— Analytical balance");

        (await CodeOf(await admin.PostAsJsonAsync($"{impacts}/records", Impact(null)))).Should().Be("REG-049");
        (await CodeOf(await admin.PostAsJsonAsync($"{impacts}/records", Impact(Guid.NewGuid())))).Should().Be("REG-051");
        (await CodeOf(await admin.PostAsJsonAsync($"{Lots}/records", new
        {
            title = "Glucose lot L-2291",
            values = new Dictionary<string, string?>
            {
                ["reagent"] = "Glucose reagent", ["lot-number"] = "L-2291", ["expiry-date"] = "2027-06-30",
                ["received-date"] = "2026-12-01", ["verification"] = "lot-to-lot", ["result"] = "accepted",
            },
            ownerUserId = (Guid?)null,
            dueDate = (string?)null,
            sourceId = equipmentId,
        }))).Should().Be("REG-050");

        var id = await IdOf(await admin.PostAsJsonAsync($"{impacts}/records", Impact(equipmentId)));
        var detail = await admin.GetFromJsonAsync<JsonElement>($"/api/register-records/{id}");
        detail.GetProperty("recordRef").GetString().Should().StartWith("OOT-");
        detail.GetProperty("sourceKind").GetString().Should().Be("Equipment");
        detail.GetProperty("sourceId").GetGuid().Should().Be(equipmentId);
        detail.GetProperty("sourceRef").GetString().Should().Be(label);

        var linked = await admin.GetFromJsonAsync<JsonElement>(
            $"/api/register-records/by-source?kind=Equipment&sourceId={equipmentId}");
        linked.GetArrayLength().Should().Be(1);
        linked[0].GetProperty("id").GetGuid().Should().Be(id);
        linked[0].GetProperty("registerCode").GetString().Should().Be("oot-impact-assessments");

        (await admin.GetFromJsonAsync<JsonElement>(
            $"/api/register-records/by-source?kind=ReferenceStandard&sourceId={equipmentId}")).GetArrayLength().Should().Be(0);
        (await CodeOf(await admin.GetAsync($"/api/register-records/by-source?kind=Sample&sourceId={equipmentId}")))
            .Should().Be("REG-052");

        // Another client finds neither the instrument nor the record raised against it.
        var (_, other) = await ProvisionAsync();
        (await other.GetFromJsonAsync<JsonElement>($"{impacts}/sources")).GetArrayLength().Should().Be(0);
        (await CodeOf(await other.PostAsJsonAsync($"{impacts}/records", Impact(equipmentId)))).Should().Be("REG-051");
        (await other.GetFromJsonAsync<JsonElement>(
            $"/api/register-records/by-source?kind=Equipment&sourceId={equipmentId}")).GetArrayLength().Should().Be(0);
    }
}
