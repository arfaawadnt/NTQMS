using System.Reflection;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NT.QAMS.Application.Authorization;
using NT.QAMS.Application.ObservationAudits;
using NT.QAMS.Application.QualityIndicators.Commands;
using NT.QAMS.Domain.ObservationAudits;
using NT.QAMS.Domain.QualityIndicators;
using NT.QAMS.Infrastructure.Persistence;
using NT.QAMS.Infrastructure.Persistence.Interceptors;
using NT.QAMS.Infrastructure.Persistence.Migrations;
using NT.QAMS.SharedKernel.Primitives;
using Xunit;

namespace NT.QAMS.Application.UnitTests.ObservationAudits;

/// <summary>
/// Observation audits end to end below the API: recording and voiding, compliance
/// by unit, month and criterion, the measurement an indicator takes from them, and
/// the upgrade grant that must match what a new client is seeded with.
/// </summary>
public class ObservationAuditHandlerTests
{
    private const string Tool = ObservationToolCatalog.HandHygiene;

    private static readonly FakeCurrentTenant Client = new() { TenantId = Guid.CreateVersion7() };
    private static readonly FakeCurrentUser User = new();
    private static readonly FixedClock Clock = new(new DateTimeOffset(2026, 12, 6, 9, 0, 0, TimeSpan.Zero));
    private static readonly FakeUserPrivileges SeesAudits = new("indicators.create", "observation-audits.view");

    private static AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"observation-{Guid.NewGuid()}")
                .AddInterceptors(new TenantStampInterceptor(Client))
                .Options,
            Client);

    private static Task<Guid> RecordAsync(
        AppDbContext db, string unit, DateOnly on, int opportunities, int compliant,
        string criterion = "before-patient", string tool = Tool) =>
        new RecordObservationAuditHandler(db, Client, User, Clock, new FakeRefGenerator())
            .Handle(
                new RecordObservationAuditCommand(tool, unit, on, [new ObservationCount(criterion, opportunities, compliant)], null, null),
                CancellationToken.None);

    private static Task VoidAsync(AppDbContext db, Guid id) =>
        new VoidObservationAuditHandler(db, User, Clock)
            .Handle(new VoidObservationAuditCommand(id, "Entered twice"), CancellationToken.None);

    private static async Task<QualityIndicator> IndicatorAsync(AppDbContext db)
    {
        var indicator = QualityIndicator.Define(
            "IND-2026-0001", "HH-1", "Hand hygiene compliance", null, "Compliant opportunities", "Opportunities observed",
            "%", 100m, IndicatorFrequency.Monthly, IndicatorDirection.HigherIsBetter);
        db.QualityIndicators.Add(indicator);
        await db.SaveChangesAsync();
        return indicator;
    }

    [Fact]
    public async Task An_audit_is_recorded_numbered_and_read_back_in_the_tools_order()
    {
        await using var db = NewContext();
        var id = await new RecordObservationAuditHandler(db, Client, User, Clock, new FakeRefGenerator())
            .Handle(
                new RecordObservationAuditCommand(
                    Tool, "ICU", new DateOnly(2026, 12, 5),
                    [new ObservationCount("after-patient", 9, 8), new ObservationCount("before-patient", 12, 9)],
                    "Morning shift", null),
                CancellationToken.None);

        var detail = await new GetObservationAuditByIdHandler(db).Handle(new GetObservationAuditByIdQuery(id), CancellationToken.None);

        detail.AuditRef.Should().Be("OBS-2026-0001");
        detail.ObserverUserId.Should().Be(User.UserId!.Value);
        detail.Counts.Select(c => c.CriterionKey).Should().Equal("before-patient", "after-patient");
        detail.Opportunities.Should().Be(21);
        detail.Compliant.Should().Be(17);
        detail.CompliancePercent.Should().Be(81.0m);
        detail.Status.Should().Be("Recorded");
    }

    [Fact]
    public async Task An_unknown_tool_is_refused_and_tomorrow_is_allowed_for_clients_ahead_of_utc()
    {
        await using var db = NewContext();

        var unknown = () => RecordAsync(db, "ICU", new DateOnly(2026, 12, 6), 5, 5, tool: "no-such-tool");
        (await unknown.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("OBS-404");

        await RecordAsync(db, "ICU", new DateOnly(2026, 12, 7), 5, 5);
        var tooFar = () => RecordAsync(db, "ICU", new DateOnly(2026, 12, 8), 5, 5);
        (await tooFar.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("OBS-002");
    }

    [Fact]
    public async Task Compliance_is_summed_by_unit_and_month_and_leaves_out_voided_audits_and_other_tools()
    {
        await using var db = NewContext();
        await RecordAsync(db, "ICU", new DateOnly(2026, 11, 3), 20, 15);
        await RecordAsync(db, "ICU", new DateOnly(2026, 11, 20), 10, 9);
        await RecordAsync(db, "ICU", new DateOnly(2026, 12, 2), 8, 8, criterion: "after-patient");
        await RecordAsync(db, "Ward 3", new DateOnly(2026, 12, 4), 40, 22);
        await VoidAsync(db, await RecordAsync(db, "Ward 3", new DateOnly(2026, 12, 4), 40, 40));
        await RecordAsync(db, "ICU", new DateOnly(2026, 12, 2), 6, 6, "wristband-present", ObservationToolCatalog.PatientIdentification);
        await RecordAsync(db, "ICU", new DateOnly(2025, 11, 30), 50, 1);

        var result = await new GetObservationComplianceHandler(db, Clock)
            .Handle(new GetObservationComplianceQuery(Tool), CancellationToken.None);

        result.From.Should().Be(new DateOnly(2026, 1, 1));
        result.To.Should().Be(new DateOnly(2026, 12, 31));
        result.Audits.Should().Be(4);
        result.Opportunities.Should().Be(78);
        result.Compliant.Should().Be(54);
        result.CompliancePercent.Should().Be(69.2m, "54 ÷ 78 = 69.23 %");

        result.ByUnitAndMonth.Select(r => (r.Unit, r.Month, r.Audits, r.Opportunities, r.Compliant, r.CompliancePercent))
            .Should().Equal(
                ("ICU", new DateOnly(2026, 11, 1), 2, 30, 24, 80.0m),
                ("ICU", new DateOnly(2026, 12, 1), 1, 8, 8, 100.0m),
                ("Ward 3", new DateOnly(2026, 12, 1), 1, 40, 22, 55.0m));

        result.ByCriterion.Should().HaveCount(5, "every criterion of the tool is listed");
        result.ByCriterion.Single(c => c.CriterionKey == "before-patient").CompliancePercent.Should().Be(65.7m, "46 ÷ 70");
        result.ByCriterion.Single(c => c.CriterionKey == "after-patient").CompliancePercent.Should().Be(100.0m);
        result.ByCriterion.Single(c => c.CriterionKey == "before-aseptic").CompliancePercent.Should().BeNull("never observed");
    }

    [Fact]
    public async Task The_list_filters_by_tool_unit_and_status()
    {
        await using var db = NewContext();
        await RecordAsync(db, "ICU", new DateOnly(2026, 12, 2), 8, 6);
        await VoidAsync(db, await RecordAsync(db, "ICU", new DateOnly(2026, 12, 3), 8, 8));
        await RecordAsync(db, "Ward 3", new DateOnly(2026, 12, 4), 4, 4);

        var handler = new GetObservationAuditsHandler(db);
        (await handler.Handle(new GetObservationAuditsQuery(Tool), CancellationToken.None)).Total.Should().Be(3);
        (await handler.Handle(new GetObservationAuditsQuery(Tool, "ICU"), CancellationToken.None)).Total.Should().Be(2);

        var recorded = await handler.Handle(new GetObservationAuditsQuery(Tool, "ICU", "Recorded"), CancellationToken.None);
        recorded.Items.Should().ContainSingle().Which.CompliancePercent.Should().Be(75.0m);
    }

    [Fact]
    public async Task A_voided_audit_cannot_be_voided_again_and_a_missing_one_is_not_found()
    {
        await using var db = NewContext();
        var id = await RecordAsync(db, "ICU", new DateOnly(2026, 12, 2), 8, 6);
        await VoidAsync(db, id);

        var again = () => VoidAsync(db, id);
        (await again.Should().ThrowAsync<InvalidStateTransitionException>()).Which.Code.Should().Be("OBS-011");

        var missing = () => VoidAsync(db, Guid.CreateVersion7());
        (await missing.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("OBS-404");
    }

    [Fact]
    public async Task An_indicator_takes_its_month_from_the_recorded_audits()
    {
        await using var db = NewContext();
        var indicator = await IndicatorAsync(db);
        await RecordAsync(db, "ICU", new DateOnly(2026, 11, 3), 20, 15);
        await RecordAsync(db, "Ward 3", new DateOnly(2026, 11, 30), 30, 27);
        await VoidAsync(db, await RecordAsync(db, "ICU", new DateOnly(2026, 11, 9), 100, 0));
        await RecordAsync(db, "ICU", new DateOnly(2026, 12, 1), 10, 1);

        await new RecordMeasurementFromObservationsHandler(db, User, SeesAudits, Clock)
            .Handle(new RecordMeasurementFromObservationsCommand(indicator.Id, Tool, new DateOnly(2026, 11, 17)), CancellationToken.None);

        var measurement = (await db.QualityIndicators.Include(i => i.Measurements).SingleAsync()).Measurements.Single();
        measurement.Period.Should().Be(new DateOnly(2026, 11, 1));
        measurement.Numerator.Should().Be(42m);
        measurement.Denominator.Should().Be(50m);
        measurement.Value.Should().Be(84m);
        measurement.Note.Should().Be("From 2 observation audit(s), tool 'hand-hygiene', all units.");
    }

    [Fact]
    public async Task An_indicator_can_take_one_unit_only()
    {
        await using var db = NewContext();
        var indicator = await IndicatorAsync(db);
        await RecordAsync(db, "ICU", new DateOnly(2026, 11, 3), 20, 15);
        await RecordAsync(db, "Ward 3", new DateOnly(2026, 11, 30), 30, 27);

        await new RecordMeasurementFromObservationsHandler(db, User, SeesAudits, Clock)
            .Handle(new RecordMeasurementFromObservationsCommand(indicator.Id, Tool, new DateOnly(2026, 11, 1), " ICU "), CancellationToken.None);

        var measurement = (await db.QualityIndicators.Include(i => i.Measurements).SingleAsync()).Measurements.Single();
        measurement.Value.Should().Be(75m);
        measurement.Note.Should().EndWith("ICU.");
    }

    [Fact]
    public async Task No_measurement_is_made_up_for_a_period_without_audits_or_for_a_user_who_cannot_see_them()
    {
        await using var db = NewContext();
        var indicator = await IndicatorAsync(db);
        await RecordAsync(db, "ICU", new DateOnly(2026, 11, 3), 20, 15);
        var command = new RecordMeasurementFromObservationsCommand(indicator.Id, Tool, new DateOnly(2026, 10, 1));

        var empty = () => new RecordMeasurementFromObservationsHandler(db, User, SeesAudits, Clock).Handle(command, CancellationToken.None);
        (await empty.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("IND-021");

        var blind = () => new RecordMeasurementFromObservationsHandler(db, User, new FakeUserPrivileges("indicators.create"), Clock)
            .Handle(command with { Period = new DateOnly(2026, 11, 1) }, CancellationToken.None);
        (await blind.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("AUTHZ-017");

        (await db.QualityIndicators.Include(i => i.Measurements).SingleAsync()).Measurements.Should().BeEmpty();
    }

    [Fact]
    public void The_upgrade_grant_matches_what_a_new_client_is_seeded_with()
    {
        var field = typeof(GrantObservationAuditPermissions).GetField("Grants", BindingFlags.NonPublic | BindingFlags.Static)!;
        var migrated = ((ValueTuple<string, string[]>[])field.GetValue(null)!)
            .ToDictionary(g => g.Item1, g => g.Item2.OrderBy(k => k, StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);

        var definitions = typeof(SystemRoleCatalog).GetMethod("Definitions", BindingFlags.NonPublic | BindingFlags.Static)!;
        var seeded = ((IEnumerable<(string Name, string Description, IReadOnlyList<string> Keys)>)definitions.Invoke(null, null)!)
            .ToDictionary(
                d => d.Name.ToUpperInvariant(),
                d => d.Keys.Where(k => k.StartsWith("observation-audits.", StringComparison.Ordinal))
                    .OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                StringComparer.Ordinal);

        migrated.Keys.Should().BeEquivalentTo(seeded.Keys);
        foreach (var (role, keys) in seeded)
        {
            migrated[role].Should().Equal(keys, "role {0}", role);
        }
    }
}
