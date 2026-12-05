using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NT.QAMS.Application.Registers;
using NT.QAMS.Domain.Files;
using NT.QAMS.Domain.Improvement;
using NT.QAMS.Domain.Registers;
using NT.QAMS.SharedKernel.MultiTenancy;
using NT.QAMS.Infrastructure.Persistence;
using NT.QAMS.Infrastructure.Persistence.Interceptors;
using NT.QAMS.SharedKernel.Primitives;
using Xunit;

namespace NT.QAMS.Application.UnitTests.Registers;

/// <summary>
/// The register engine's use cases: shipped definitions are stored once and
/// versioned when a release changes them, and records are captured, listed and
/// moved through their stages under the definition version they were created on.
/// </summary>
public class RegisterHandlerTests
{
    private const string Code = SystemRegisterCatalog.ReagentLotAcceptance;

    private static readonly FakeCurrentTenant Client = new() { TenantId = Guid.CreateVersion7() };
    private static readonly FakeCurrentUser User = new();

    /// <summary>A user with the ordinary register permissions but no access to confidential registers.</summary>
    private static readonly FakeUserPrivileges Staff = new("registers.view", "registers.create", "registers.edit");

    /// <summary>The registers every user with the register permissions is offered.</summary>
    private static readonly IReadOnlyList<SystemRegister> Open =
        SystemRegisterCatalog.All.Where(r => !r.Spec.Confidential).ToList();

    /// <summary>The same, plus access to confidential registers.</summary>
    private static readonly FakeUserPrivileges Manager =
        new("registers.view", "registers.create", "registers.edit", "confidential-registers.view");
    private static readonly FixedClock Clock = new(new DateTimeOffset(2026, 12, 6, 9, 0, 0, TimeSpan.Zero));

    private static AppDbContext NewContext(string? name = null) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(name ?? $"registers-{Guid.NewGuid()}")
                .AddInterceptors(new TenantStampInterceptor(Client))
                .Options,
            Client);

    private static async Task<AppDbContext> SeededAsync()
    {
        var db = NewContext();
        (await SystemRegisters.SeedAsync(db, CancellationToken.None)).Should().BeTrue();
        await db.SaveChangesAsync(CancellationToken.None);
        return db;
    }

    private static Dictionary<string, string?> Lot(string lot = "L-2291") => new()
    {
        ["reagent"] = "Glucose reagent",
        ["lot-number"] = lot,
        ["expiry-date"] = "2027-06-30",
        ["received-date"] = "2026-12-01",
        ["verification"] = "lot-to-lot",
        ["result"] = "accepted",
    };

    private static Task<Guid> CreateAsync(AppDbContext db, string title = "Glucose lot L-2291", string code = Code) =>
        new CreateRegisterRecordHandler(db, Staff, Client, new FakeRefGenerator())
            .Handle(new CreateRegisterRecordCommand(code, title, Lot(), null, null), CancellationToken.None);

    [Fact]
    public async Task Seeding_stores_each_shipped_register_once()
    {
        await using var db = await SeededAsync();

        (await SystemRegisters.SeedAsync(db, CancellationToken.None)).Should().BeFalse("nothing changed");

        var stored = await db.RegisterDefinitions.ToListAsync();
        stored.Should().HaveCount(SystemRegisterCatalog.All.Count);
        stored.Should().OnlyContain(d => d.Version == 1);
    }

    [Fact]
    public async Task A_changed_register_gets_a_new_version_and_the_stored_one_is_left_alone()
    {
        await using var db = NewContext();
        var shipped = SystemRegisterCatalog.All.Single(r => r.Code == Code).Spec;
        var older = shipped with { Fields = shipped.Fields.Take(3).ToList() };
        db.RegisterDefinitions.Add(RegisterDefinition.Create(Code, 1, older));
        await db.SaveChangesAsync();

        (await SystemRegisters.SeedAsync(db, CancellationToken.None)).Should().BeTrue();
        await db.SaveChangesAsync();

        var versions = await db.RegisterDefinitions.Where(d => d.Code == Code).OrderBy(d => d.Version).ToListAsync();
        versions.Select(d => d.Version).Should().Equal(1, 2);
        versions[0].Spec.Fields.Should().HaveCount(3);
        versions[1].Spec.Fields.Should().HaveCount(shipped.Fields.Count);

        var current = await new GetRegisterHandler(db, Staff).Handle(new GetRegisterQuery(Code), CancellationToken.None);
        current.Version.Should().Be(2);
    }

    [Fact]
    public async Task The_register_list_counts_this_clients_open_and_total_records()
    {
        await using var db = await SeededAsync();
        var first = await CreateAsync(db);
        await CreateAsync(db, "Second lot");
        await new VoidRegisterRecordHandler(db, Staff).Handle(new VoidRegisterRecordCommand(first, "Duplicate entry"), CancellationToken.None);

        var list = await new GetRegistersHandler(db, Staff).Handle(new GetRegistersQuery(), CancellationToken.None);

        list.Should().HaveCount(Open.Count);
        list.Select(r => r.Name.En).Should().BeInAscendingOrder(StringComparer.Ordinal);
        var lots = list.Single(r => r.Code == Code);
        lots.OpenRecords.Should().Be(1);
        lots.TotalRecords.Should().Be(2);
        lots.Name.Ar.Should().NotBeNullOrWhiteSpace();
        list.Where(r => r.Code != Code).Should().OnlyContain(r => r.TotalRecords == 0);
    }

    [Fact]
    public async Task A_record_is_numbered_from_the_registers_prefix_and_reads_back_with_its_definition()
    {
        await using var db = await SeededAsync();

        var id = await CreateAsync(db);

        var detail = await new GetRegisterRecordByIdHandler(db, Staff).Handle(new GetRegisterRecordByIdQuery(id), CancellationToken.None);
        detail.RecordRef.Should().StartWith("RLA-");
        detail.Status.Should().Be("Open");
        detail.StageKey.Should().Be("open");
        detail.Values["lot-number"].Should().Be("L-2291");
        detail.Definition.Code.Should().Be(Code);
        detail.Definition.Fields.Single(f => f.Key == "result").Choices.Select(c => c.Value)
            .Should().Equal("accepted", "accepted-with-conditions", "rejected");
        detail.Definition.Fields.Single(f => f.Key == "result").Type.Should().Be("Choice");
    }

    [Fact]
    public async Task A_refused_record_draws_no_number()
    {
        await using var db = await SeededAsync();
        var numbers = new FakeRefGenerator();
        var handler = new CreateRegisterRecordHandler(db, Staff, Client, numbers);
        var incomplete = Lot();
        incomplete.Remove("expiry-date");

        var act = () => handler.Handle(new CreateRegisterRecordCommand(Code, "No expiry", incomplete, null, null), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-021");
        (await numbers.NextAsync(Client.TenantId!.Value, "RLA", CancellationToken.None)).Should().EndWith("0001");
        (await db.RegisterRecords.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task An_unknown_register_or_record_is_not_found()
    {
        await using var db = await SeededAsync();

        var unknownRegister = () => CreateAsync(db, code: "no-such-register");
        var unknownRecord = () => new GetRegisterRecordByIdHandler(db, Staff)
            .Handle(new GetRegisterRecordByIdQuery(Guid.CreateVersion7()), CancellationToken.None);
        var unknownList = () => new GetRegisterRecordsHandler(db, Staff)
            .Handle(new GetRegisterRecordsQuery("no-such-register"), CancellationToken.None);

        (await unknownRegister.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-404");
        (await unknownRecord.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-404");
        (await unknownList.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-404");
    }

    [Fact]
    public async Task The_record_list_filters_by_status_and_search_and_names_each_stage()
    {
        await using var db = await SeededAsync();
        var first = await CreateAsync(db, "Glucose lot L-2291");
        await CreateAsync(db, "Urea lot U-77");
        await new CloseRegisterRecordHandler(db, Staff, User, Clock)
            .Handle(new CloseRegisterRecordCommand(first, "Verified"), CancellationToken.None);
        var handler = new GetRegisterRecordsHandler(db, Staff);

        var all = await handler.Handle(new GetRegisterRecordsQuery(Code), CancellationToken.None);
        var open = await handler.Handle(new GetRegisterRecordsQuery(Code, Status: "open"), CancellationToken.None);
        var found = await handler.Handle(new GetRegisterRecordsQuery(Code, Search: "GLUCOSE"), CancellationToken.None);
        var other = await handler.Handle(
            new GetRegisterRecordsQuery(SystemRegisterCatalog.ExternalDocuments), CancellationToken.None);

        all.Total.Should().Be(2);
        open.Items.Should().ContainSingle().Which.Title.Should().Be("Urea lot U-77");
        open.Items[0].StageLabel!.En.Should().Be("Open");
        found.Items.Should().ContainSingle().Which.Status.Should().Be("Closed");
        found.Items[0].StageLabel!.En.Should().Be("Completed");
        other.Total.Should().Be(0, "a register lists only its own records");
    }

    [Fact]
    public async Task A_record_is_edited_moved_sent_back_and_closed_with_its_history_kept()
    {
        await using var db = await SeededAsync();
        const string register = SystemRegisterCatalog.ExternalDocuments;
        var values = new Dictionary<string, string?>
        {
            ["issuer"] = "ISO",
            ["edition"] = "2022",
            ["last-currency-check"] = "2026-12-01",
            ["next-currency-check"] = "2027-12-01",
            ["is-current"] = "true",
        };
        var id = await new CreateRegisterRecordHandler(db, Staff, Client, new FakeRefGenerator())
            .Handle(new CreateRegisterRecordCommand(register, "ISO 15189", values, null, null), CancellationToken.None);

        values["edition"] = "2022 (4th)";
        await new UpdateRegisterRecordHandler(db, Staff)
            .Handle(new UpdateRegisterRecordCommand(id, "ISO 15189:2022", values, User.UserId, new DateOnly(2027, 12, 1)), CancellationToken.None);
        await new AdvanceRegisterRecordHandler(db, Staff, User, Clock)
            .Handle(new AdvanceRegisterRecordCommand(id, null), CancellationToken.None);
        await new SendBackRegisterRecordHandler(db, Staff, User, Clock)
            .Handle(new SendBackRegisterRecordCommand(id, "Add the document number"), CancellationToken.None);
        await new AdvanceRegisterRecordHandler(db, Staff, User, Clock)
            .Handle(new AdvanceRegisterRecordCommand(id, "Number added"), CancellationToken.None);
        await new CloseRegisterRecordHandler(db, Staff, User, Clock)
            .Handle(new CloseRegisterRecordCommand(id, null), CancellationToken.None);

        var detail = await new GetRegisterRecordByIdHandler(db, Staff).Handle(new GetRegisterRecordByIdQuery(id), CancellationToken.None);
        detail.Title.Should().Be("ISO 15189:2022");
        detail.Values["edition"].Should().Be("2022 (4th)");
        detail.OwnerUserId.Should().Be(User.UserId);
        detail.DueDate.Should().Be(new DateOnly(2027, 12, 1));
        detail.Status.Should().Be("Closed");
        detail.History.Select(h => (h.FromStage, h.ToStage)).Should().Equal(
            ("draft", "review"), ("review", "draft"), ("draft", "review"), ("review", "approved"));
        detail.History.Should().OnlyContain(h => h.ByUserId == User.UserId && h.AtUtc == Clock.UtcNow);

        var edit = () => new UpdateRegisterRecordHandler(db, Staff)
            .Handle(new UpdateRegisterRecordCommand(id, "Changed", values, null, null), CancellationToken.None);
        (await edit.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-031");
    }

    [Fact]
    public async Task A_record_keeps_the_definition_version_it_was_created_under()
    {
        await using var db = await SeededAsync();
        var id = await CreateAsync(db);
        var shipped = SystemRegisterCatalog.All.Single(r => r.Code == Code).Spec;
        var newer = shipped with
        {
            Stages = [.. shipped.Stages.Take(1), new RegisterStage("checked", new RegisterText("Checked", "تم الفحص", "Vérifié")), shipped.Stages[^1]],
        };
        db.RegisterDefinitions.Add(RegisterDefinition.Create(Code, 2, newer));
        await db.SaveChangesAsync();

        await new CloseRegisterRecordHandler(db, Staff, User, Clock)
            .Handle(new CloseRegisterRecordCommand(id, null), CancellationToken.None);

        var detail = await new GetRegisterRecordByIdHandler(db, Staff).Handle(new GetRegisterRecordByIdQuery(id), CancellationToken.None);
        detail.Definition.Version.Should().Be(1);
        detail.Status.Should().Be("Closed", "version 1 closes straight from its first stage");

        var newId = await CreateAsync(db, "Captured under version 2");
        var created = await new GetRegisterRecordByIdHandler(db, Staff).Handle(new GetRegisterRecordByIdQuery(newId), CancellationToken.None);
        created.Definition.Version.Should().Be(2);
        created.Definition.Stages.Select(s => s.Key).Should().Equal("open", "checked", "completed");
    }

    [Fact]
    public async Task Another_client_sees_none_of_this_clients_records()
    {
        var name = $"registers-{Guid.NewGuid()}";
        await using (var db = NewContext(name))
        {
            await SystemRegisters.SeedAsync(db, CancellationToken.None);
            await db.SaveChangesAsync();
            await CreateAsync(db);
        }

        var other = new FakeCurrentTenant { TenantId = Guid.CreateVersion7() };
        await using var otherDb = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options, other);

        var list = await new GetRegistersHandler(otherDb, Staff).Handle(new GetRegistersQuery(), CancellationToken.None);
        var records = await new GetRegisterRecordsHandler(otherDb, Staff).Handle(new GetRegisterRecordsQuery(Code), CancellationToken.None);

        list.Should().HaveCount(Open.Count, "definitions are shared by every client");
        list.Should().OnlyContain(r => r.TotalRecords == 0);
        records.Total.Should().Be(0);
    }

    // ── Confidential registers ───────────────────────────────────────────────

    private static Dictionary<string, string?> Appraisal() => new()
    {
        ["staff-member"] = "A. Analyst",
        ["period-from"] = "2026-01-01",
        ["period-to"] = "2026-12-31",
        ["appraiser"] = "Lab Director",
        ["rating"] = "meets",
    };

    [Fact]
    public async Task A_confidential_register_is_left_out_of_the_list_for_a_user_without_access()
    {
        await using var db = await SeededAsync();

        var staff = await new GetRegistersHandler(db, Staff).Handle(new GetRegistersQuery(), CancellationToken.None);
        var manager = await new GetRegistersHandler(db, Manager).Handle(new GetRegistersQuery(), CancellationToken.None);

        var confidential = SystemRegisterCatalog.All.Where(r => r.Spec.Confidential).Select(r => r.Code).ToList();
        confidential.Should().BeEquivalentTo(
            [SystemRegisterCatalog.PerformanceAppraisals, SystemRegisterCatalog.StaffingPlans, SystemRegisterCatalog.BudgetReviews]);
        staff.Select(r => r.Code).Should().NotIntersectWith(confidential);
        staff.Should().HaveCount(SystemRegisterCatalog.All.Count - confidential.Count);
        manager.Where(r => r.Confidential).Select(r => r.Code).Should().BeEquivalentTo(confidential);
    }

    [Fact]
    public async Task Every_operation_on_a_confidential_register_is_refused_without_access()
    {
        await using var db = await SeededAsync();
        const string register = SystemRegisterCatalog.PerformanceAppraisals;
        var id = await new CreateRegisterRecordHandler(db, Manager, Client, new FakeRefGenerator())
            .Handle(new CreateRegisterRecordCommand(register, "Appraisal 2026", Appraisal(), null, null), CancellationToken.None);

        var attempts = new Func<Task>[]
        {
            () => new GetRegisterHandler(db, Staff).Handle(new GetRegisterQuery(register), CancellationToken.None),
            () => new GetRegisterRecordsHandler(db, Staff).Handle(new GetRegisterRecordsQuery(register), CancellationToken.None),
            () => new GetRegisterRecordByIdHandler(db, Staff).Handle(new GetRegisterRecordByIdQuery(id), CancellationToken.None),
            () => new CreateRegisterRecordHandler(db, Staff, Client, new FakeRefGenerator())
                .Handle(new CreateRegisterRecordCommand(register, "Mine", Appraisal(), null, null), CancellationToken.None),
            () => new UpdateRegisterRecordHandler(db, Staff)
                .Handle(new UpdateRegisterRecordCommand(id, "Changed", Appraisal(), null, null), CancellationToken.None),
            () => new AdvanceRegisterRecordHandler(db, Staff, User, Clock)
                .Handle(new AdvanceRegisterRecordCommand(id, null), CancellationToken.None),
            () => new VoidRegisterRecordHandler(db, Staff).Handle(new VoidRegisterRecordCommand(id, "No"), CancellationToken.None),
            () => new AttachRegisterEvidenceHandler(db, Staff, User, Clock)
                .Handle(new AttachRegisterEvidenceCommand(id, Guid.CreateVersion7()), CancellationToken.None),
            () => new LinkRegisterRecordNcHandler(db, Staff).Handle(new LinkRegisterRecordNcCommand(id, "NC-1"), CancellationToken.None),
        };

        foreach (var attempt in attempts)
        {
            (await attempt.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("AUTHZ-016");
        }

        var detail = await new GetRegisterRecordByIdHandler(db, Manager).Handle(new GetRegisterRecordByIdQuery(id), CancellationToken.None);
        detail.Title.Should().Be("Appraisal 2026");
        detail.Status.Should().Be("Open");
        detail.Definition.Confidential.Should().BeTrue();
    }

    // ── Evidence and the link to a nonconformance ────────────────────────────

    private static async Task<FileReference> StoredFileAsync(AppDbContext db, string name = "certificate.pdf")
    {
        var file = FileReference.Register(name, "application/pdf", new string('a', 64), 1024, $"key/{Guid.NewGuid():N}");
        ((ITenantScoped)file).TenantId = Client.TenantId!.Value;
        db.Files.Add(file);
        await db.SaveChangesAsync();
        return file;
    }

    [Fact]
    public async Task Evidence_is_attached_under_the_stored_files_own_name_and_can_be_removed_while_open()
    {
        await using var db = await SeededAsync();
        var id = await CreateAsync(db);
        var file = await StoredFileAsync(db);
        var attach = new AttachRegisterEvidenceHandler(db, Staff, User, Clock);

        var evidenceId = await attach.Handle(new AttachRegisterEvidenceCommand(id, file.Id), CancellationToken.None);

        var detail = await new GetRegisterRecordByIdHandler(db, Staff).Handle(new GetRegisterRecordByIdQuery(id), CancellationToken.None);
        detail.Evidence.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Id = evidenceId, FileId = file.Id, FileName = "certificate.pdf", AddedByUserId = User.UserId, AddedAtUtc = Clock.UtcNow });

        var again = () => attach.Handle(new AttachRegisterEvidenceCommand(id, file.Id), CancellationToken.None);
        (await again.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-043");
        var unknown = () => attach.Handle(new AttachRegisterEvidenceCommand(id, Guid.CreateVersion7()), CancellationToken.None);
        (await unknown.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-404");

        await new RemoveRegisterEvidenceHandler(db, Staff).Handle(new RemoveRegisterEvidenceCommand(id, evidenceId), CancellationToken.None);
        (await new GetRegisterRecordByIdHandler(db, Staff).Handle(new GetRegisterRecordByIdQuery(id), CancellationToken.None))
            .Evidence.Should().BeEmpty();
        (await db.Files.CountAsync()).Should().Be(1, "detaching evidence keeps the stored file");
    }

    [Fact]
    public async Task Evidence_cannot_be_added_to_or_removed_from_a_closed_record()
    {
        await using var db = await SeededAsync();
        var id = await CreateAsync(db);
        var file = await StoredFileAsync(db);
        var evidenceId = await new AttachRegisterEvidenceHandler(db, Staff, User, Clock)
            .Handle(new AttachRegisterEvidenceCommand(id, file.Id), CancellationToken.None);
        await new CloseRegisterRecordHandler(db, Staff, User, Clock).Handle(new CloseRegisterRecordCommand(id, null), CancellationToken.None);

        var other = await StoredFileAsync(db, "second.pdf");
        var add = () => new AttachRegisterEvidenceHandler(db, Staff, User, Clock)
            .Handle(new AttachRegisterEvidenceCommand(id, other.Id), CancellationToken.None);
        var remove = () => new RemoveRegisterEvidenceHandler(db, Staff)
            .Handle(new RemoveRegisterEvidenceCommand(id, evidenceId), CancellationToken.None);

        (await add.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-031");
        (await remove.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-031");
    }

    [Fact]
    public async Task A_record_is_linked_to_a_nonconformance_by_its_number_and_unlinked_again()
    {
        await using var db = await SeededAsync();
        var id = await CreateAsync(db);
        var nc = Nonconformance.Raise("NC-2026-0007", "Rejected reagent lot", "Lot failed lot-to-lot", 3, 2, NcSourceType.Internal, Guid.CreateVersion7());
        ((ITenantScoped)nc).TenantId = Client.TenantId!.Value;
        db.Nonconformances.Add(nc);
        await db.SaveChangesAsync();
        var link = new LinkRegisterRecordNcHandler(db, Staff);

        await link.Handle(new LinkRegisterRecordNcCommand(id, " nc-2026-0007 "), CancellationToken.None);

        var linked = await new GetRegisterRecordByIdHandler(db, Staff).Handle(new GetRegisterRecordByIdQuery(id), CancellationToken.None);
        linked.LinkedNcId.Should().Be(nc.Id);
        linked.LinkedNcRef.Should().Be("NC-2026-0007");

        var unknown = () => link.Handle(new LinkRegisterRecordNcCommand(id, "NC-2026-9999"), CancellationToken.None);
        (await unknown.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-048");

        await new UnlinkRegisterRecordNcHandler(db, Staff).Handle(new UnlinkRegisterRecordNcCommand(id), CancellationToken.None);
        (await new GetRegisterRecordByIdHandler(db, Staff).Handle(new GetRegisterRecordByIdQuery(id), CancellationToken.None))
            .LinkedNcRef.Should().BeNull();
        var twice = () => new UnlinkRegisterRecordNcHandler(db, Staff).Handle(new UnlinkRegisterRecordNcCommand(id), CancellationToken.None);
        (await twice.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("REG-047");
    }
}
