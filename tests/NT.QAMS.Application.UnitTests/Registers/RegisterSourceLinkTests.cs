using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NT.QAMS.Application.Registers;
using NT.QAMS.Domain.AnalyticalQuality;
using NT.QAMS.Domain.Equipment;
using NT.QAMS.Domain.Registers;
using NT.QAMS.Infrastructure.Persistence;
using NT.QAMS.Infrastructure.Persistence.Interceptors;
using NT.QAMS.SharedKernel.Primitives;
using Xunit;

namespace NT.QAMS.Application.UnitTests.Registers;

/// <summary>
/// Registers with a source: a record is raised against one real instrument, QC
/// run, PT plan or reference standard of this client, keeps its label, and is
/// listed on that record's own page.
/// </summary>
public class RegisterSourceLinkTests
{
    private static readonly FakeCurrentTenant Client = new() { TenantId = Guid.CreateVersion7() };
    private static readonly FakeUserPrivileges Staff = new("registers.view", "registers.create", "registers.edit");
    private static readonly DateTimeOffset MeasuredAt = new(2026, 12, 6, 7, 30, 0, TimeSpan.Zero);

    private static AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"register-sources-{Guid.NewGuid()}")
                .AddInterceptors(new TenantStampInterceptor(Client))
                .Options,
            Client);

    private static async Task<AppDbContext> SeededAsync()
    {
        var db = NewContext();
        await SystemRegisters.SeedAsync(db, CancellationToken.None);
        await db.SaveChangesAsync(CancellationToken.None);
        return db;
    }

    private static async Task<EquipmentItem> EquipmentAsync(AppDbContext db, string code = "EQ-0001", string name = "Analyser A")
    {
        var item = EquipmentItem.Register(code, name, "SN-" + code, null, 365, 30);
        db.EquipmentItems.Add(item);
        await db.SaveChangesAsync(CancellationToken.None);
        return item;
    }

    private static async Task<(QcProfile Profile, QcRun Rejected, QcRun Accepted)> QcAsync(AppDbContext db)
    {
        var profile = QcProfile.Create("Glucose", "Analyser A", "LOT-7", 100m, 2m);
        db.QcProfiles.Add(profile);
        var rejected = QcRun.Record(
            profile.Id, 108m, 4m, new WestgardVerdict(WestgardOutcome.OutOfControl, ["1-3s"]), "tech", MeasuredAt);
        var accepted = QcRun.Record(profile.Id, 100m, 0m, WestgardVerdict.InControl, "tech", MeasuredAt.AddHours(1));
        db.QcRuns.AddRange(rejected, accepted);
        await db.SaveChangesAsync(CancellationToken.None);
        return (profile, rejected, accepted);
    }

    private static Dictionary<string, string?> Impact() => new()
    {
        ["event-date"] = "2026-12-05",
        ["failure"] = "Calibration check outside limits",
        ["results-affected"] = "Glucose results since 1 December",
        ["patient-impact"] = "possible",
        ["action"] = "Instrument withdrawn and recalibrated",
    };

    private static Dictionary<string, string?> Exception() => new()
    {
        ["results-held"] = "true",
        ["patient-impact"] = "none",
        ["corrective-action"] = "Control repeated after recalibration",
    };

    private static Task<Guid> CreateAsync(
        AppDbContext db, string code, Dictionary<string, string?> values, Guid? sourceId, FakeRefGenerator? refs = null) =>
        new CreateRegisterRecordHandler(db, Staff, Client, refs ?? new FakeRefGenerator())
            .Handle(new CreateRegisterRecordCommand(code, "Follow-up", values, null, null, sourceId), CancellationToken.None);

    private static Task<IReadOnlyList<NT.QAMS.Contracts.Registers.LinkedRegisterRecordDto>> BySourceAsync(
        AppDbContext db, RegisterSourceKind kind, Guid? sourceId, Guid? parentId = null) =>
        new GetRegisterRecordsBySourceHandler(db, Staff)
            .Handle(new GetRegisterRecordsBySourceQuery(kind.ToString(), sourceId, parentId), CancellationToken.None);

    [Fact]
    public void The_four_follow_up_registers_each_name_the_kind_of_record_they_follow()
    {
        SystemRegisterCatalog.All.Where(r => r.Spec.Source is not null)
            .ToDictionary(r => r.Code, r => r.Spec.Source!.Value)
            .Should().BeEquivalentTo(new Dictionary<string, RegisterSourceKind>
            {
                [SystemRegisterCatalog.OotImpactAssessments] = RegisterSourceKind.Equipment,
                [SystemRegisterCatalog.QcExceptions] = RegisterSourceKind.QcRun,
                [SystemRegisterCatalog.AlternativeAssessments] = RegisterSourceKind.PtPlan,
                [SystemRegisterCatalog.TraceabilityChains] = RegisterSourceKind.ReferenceStandard,
            });
    }

    [Fact]
    public async Task A_record_is_raised_against_an_instrument_and_keeps_its_label()
    {
        await using var db = await SeededAsync();
        var item = await EquipmentAsync(db);

        var id = await CreateAsync(db, SystemRegisterCatalog.OotImpactAssessments, Impact(), item.Id);

        var detail = await new GetRegisterRecordByIdHandler(db, Staff)
            .Handle(new GetRegisterRecordByIdQuery(id), CancellationToken.None);
        detail.SourceKind.Should().Be("Equipment");
        detail.SourceId.Should().Be(item.Id);
        detail.SourceRef.Should().Be("EQ-0001 — Analyser A");
        detail.Definition.Source.Should().Be("Equipment");
    }

    [Fact]
    public async Task A_record_without_a_source_or_with_an_unknown_one_is_refused_and_draws_no_number()
    {
        await using var db = await SeededAsync();
        var refs = new FakeRefGenerator();

        var missing = () => CreateAsync(db, SystemRegisterCatalog.OotImpactAssessments, Impact(), null, refs);
        (await missing.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-049");

        var unknown = () => CreateAsync(db, SystemRegisterCatalog.OotImpactAssessments, Impact(), Guid.CreateVersion7(), refs);
        (await unknown.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-051");

        // A reference standard's id is not an instrument's.
        var standard = ReferenceStandard.Register(
            "RS-0001", "Glucose CRM", ReferenceStandardType.CertifiedReferenceMaterial, "NIST SRM 917",
            null, null, null, null, null, new DateOnly(2026, 1, 1), null);
        db.ReferenceStandards.Add(standard);
        await db.SaveChangesAsync(CancellationToken.None);
        var wrongKind = () => CreateAsync(db, SystemRegisterCatalog.OotImpactAssessments, Impact(), standard.Id, refs);
        (await wrongKind.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-051");

        (await db.RegisterRecords.CountAsync()).Should().Be(0);
        var item = await EquipmentAsync(db);
        var id = await CreateAsync(db, SystemRegisterCatalog.OotImpactAssessments, Impact(), item.Id, refs);
        (await db.RegisterRecords.SingleAsync(r => r.Id == id)).RecordRef.Should().EndWith("0001", "refused records drew no number");
    }

    [Fact]
    public async Task A_register_without_a_source_refuses_one()
    {
        await using var db = await SeededAsync();
        var item = await EquipmentAsync(db);
        var values = new Dictionary<string, string?>
        {
            ["reagent"] = "Glucose reagent", ["lot-number"] = "L-1", ["expiry-date"] = "2027-06-30",
            ["received-date"] = "2026-12-01", ["verification"] = "lot-to-lot", ["result"] = "accepted",
        };

        var act = () => CreateAsync(db, SystemRegisterCatalog.ReagentLotAcceptance, values, item.Id);

        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-050");
    }

    [Fact]
    public async Task Retired_instruments_are_not_offered_and_cannot_be_chosen()
    {
        await using var db = await SeededAsync();
        var inUse = await EquipmentAsync(db, "EQ-0001", "Analyser A");
        var retired = await EquipmentAsync(db, "EQ-0002", "Analyser B");
        retired.Retire();
        await db.SaveChangesAsync(CancellationToken.None);
        var sources = new GetRegisterSourcesHandler(db, Staff);

        var all = await sources.Handle(new GetRegisterSourcesQuery(SystemRegisterCatalog.OotImpactAssessments), CancellationToken.None);
        all.Select(o => o.Id).Should().Equal(inUse.Id);

        var searched = await sources.Handle(
            new GetRegisterSourcesQuery(SystemRegisterCatalog.OotImpactAssessments, "analyser b"), CancellationToken.None);
        searched.Should().BeEmpty();

        var act = () => CreateAsync(db, SystemRegisterCatalog.OotImpactAssessments, Impact(), retired.Id);
        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-051");

        var none = await sources.Handle(new GetRegisterSourcesQuery(SystemRegisterCatalog.ReagentLotAcceptance), CancellationToken.None);
        none.Should().BeEmpty("a register without a source has nothing to choose from");
    }

    [Fact]
    public async Task A_qc_exception_is_raised_only_against_a_run_that_broke_a_rule()
    {
        await using var db = await SeededAsync();
        var (_, rejected, accepted) = await QcAsync(db);

        var options = await new GetRegisterSourcesHandler(db, Staff)
            .Handle(new GetRegisterSourcesQuery(SystemRegisterCatalog.QcExceptions), CancellationToken.None);
        options.Should().ContainSingle().Which.Should().Be(
            new NT.QAMS.Contracts.Registers.RegisterSourceOptionDto(rejected.Id, "Glucose · Analyser A · 2026-12-06 07:30 UTC · 1-3s"));

        var inControl = () => CreateAsync(db, SystemRegisterCatalog.QcExceptions, Exception(), accepted.Id);
        (await inControl.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-051");

        var id = await CreateAsync(db, SystemRegisterCatalog.QcExceptions, Exception(), rejected.Id);
        (await db.RegisterRecords.SingleAsync(r => r.Id == id)).SourceRef.Should().Contain("1-3s");
    }

    [Fact]
    public async Task A_source_page_lists_the_records_raised_against_it_and_a_qc_profile_those_of_its_runs()
    {
        await using var db = await SeededAsync();
        var first = await EquipmentAsync(db, "EQ-0001", "Analyser A");
        var second = await EquipmentAsync(db, "EQ-0002", "Analyser B");
        var (profile, rejected, _) = await QcAsync(db);
        var refs = new FakeRefGenerator();
        var impact = await CreateAsync(db, SystemRegisterCatalog.OotImpactAssessments, Impact(), first.Id, refs);
        await CreateAsync(db, SystemRegisterCatalog.OotImpactAssessments, Impact(), second.Id, refs);
        var exception = await CreateAsync(db, SystemRegisterCatalog.QcExceptions, Exception(), rejected.Id, refs);

        var ofFirst = await BySourceAsync(db, RegisterSourceKind.Equipment, first.Id);
        ofFirst.Should().ContainSingle();
        ofFirst[0].Id.Should().Be(impact);
        ofFirst[0].RegisterCode.Should().Be(SystemRegisterCatalog.OotImpactAssessments);
        ofFirst[0].StageLabel!.En.Should().Be("Draft");
        ofFirst[0].SourceRef.Should().Be("EQ-0001 — Analyser A");

        (await BySourceAsync(db, RegisterSourceKind.QcRun, rejected.Id)).Select(r => r.Id).Should().Equal(exception);
        (await BySourceAsync(db, RegisterSourceKind.QcRun, null, profile.Id)).Select(r => r.Id).Should().Equal(exception);
        (await BySourceAsync(db, RegisterSourceKind.QcRun, null, Guid.CreateVersion7())).Should().BeEmpty();

        // The same id under another kind finds nothing.
        (await BySourceAsync(db, RegisterSourceKind.ReferenceStandard, first.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task The_source_page_query_refuses_an_unknown_kind_and_a_malformed_request()
    {
        await using var db = await SeededAsync();
        var handler = new GetRegisterRecordsBySourceHandler(db, Staff);
        var id = Guid.CreateVersion7();

        var unknownKind = () => handler.Handle(new GetRegisterRecordsBySourceQuery("Sample", id), CancellationToken.None);
        (await unknownKind.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-052");

        var neither = () => handler.Handle(new GetRegisterRecordsBySourceQuery("Equipment", null), CancellationToken.None);
        (await neither.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-053");

        var both = () => handler.Handle(new GetRegisterRecordsBySourceQuery("QcRun", id, id), CancellationToken.None);
        (await both.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-053");

        var parentOfEquipment = () => handler.Handle(new GetRegisterRecordsBySourceQuery("Equipment", null, id), CancellationToken.None);
        (await parentOfEquipment.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-053");
    }

    [Fact]
    public async Task Pt_plans_and_reference_standards_are_offered_under_their_numbers()
    {
        await using var db = await SeededAsync();
        var plan = PtPlan.Create("PTP-2026-0001", 2026);
        db.PtPlans.Add(plan);
        var standard = ReferenceStandard.Register(
            "RS-0001", "Glucose CRM", ReferenceStandardType.CertifiedReferenceMaterial, "NIST SRM 917",
            null, null, null, null, null, new DateOnly(2026, 1, 1), null);
        db.ReferenceStandards.Add(standard);
        await db.SaveChangesAsync(CancellationToken.None);
        var sources = new GetRegisterSourcesHandler(db, Staff);

        (await sources.Handle(new GetRegisterSourcesQuery(SystemRegisterCatalog.AlternativeAssessments), CancellationToken.None))
            .Should().ContainSingle().Which.Label.Should().Be("PTP-2026-0001 (2026)");
        (await sources.Handle(new GetRegisterSourcesQuery(SystemRegisterCatalog.TraceabilityChains, Id: standard.Id), CancellationToken.None))
            .Should().ContainSingle().Which.Label.Should().Be("RS-0001 — Glucose CRM");
    }
}
