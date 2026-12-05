using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NT.QAMS.Domain.Registers;
using NT.QAMS.SharedKernel.MultiTenancy;
using Xunit;

namespace NT.QAMS.IntegrationTests;

/// <summary>
/// The register engine against a REAL PostgreSQL server: the tenant tables carry
/// FORCE RLS, the status column is fenced by its CHECK domain, a record number
/// is unique per client, and a closed record is frozen by the database itself.
/// EF InMemory enforces none of these.
/// </summary>
[Collection("real-postgres")]
public sealed class RegisterRecordIntegrityTests(RealPostgresFixture fx)
{
    private const string UniqueViolation = "23505";
    private const string CheckViolation = "23514";
    private static readonly DateTimeOffset At = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    private static RegisterText T(string en) => new(en, en, en);

    private static RegisterDefinition ProbeDefinition() => RegisterDefinition.Create(
        $"probe-{Guid.NewGuid():N}"[..30],
        1,
        new RegisterSpec(
            T("Integrity probe"), "PRB", [],
            [new RegisterField("subject", T("Subject"), RegisterFieldType.Text, Required: true)],
            [new RegisterStage("open", T("Open")), new RegisterStage("completed", T("Completed"))]));

    private static RegisterRecord ProbeRecord(RegisterDefinition definition, Guid tenant, string recordRef)
    {
        var record = RegisterRecord.Create(
            definition, recordRef, "Probe", new Dictionary<string, string?> { ["subject"] = "Probe" }, null, null);
        ((ITenantScoped)record).TenantId = tenant;
        return record;
    }

    [SkippableFact]
    public async Task Every_register_tenant_table_forces_row_level_security()
    {
        Skip.IfNot(fx.Available, fx.Unavailable ?? "PostgreSQL unavailable");

        using var db = fx.CreateContext(out _);
        var flags = await db.Database
            .SqlQueryRaw<string>(
                "SELECT relname || ':' || relrowsecurity || ':' || relforcerowsecurity AS \"Value\" FROM pg_class c "
                + "JOIN pg_namespace n ON n.oid = c.relnamespace "
                + "WHERE n.nspname = 'qams' AND relname IN ('register_evidence', 'register_record', 'register_stage_change') ORDER BY relname")
            .ToListAsync();

        flags.Should().Equal(
            "register_evidence:true:true", "register_record:true:true", "register_stage_change:true:true");
    }

    [SkippableFact]
    public async Task The_database_refuses_a_bad_status_a_duplicate_number_and_any_change_to_a_closed_record()
    {
        Skip.IfNot(fx.Available, fx.Unavailable ?? "PostgreSQL unavailable");

        using var db = fx.CreateContext(out var ctx);
        ctx.Elevate();
        await using var tx = await db.Database.BeginTransactionAsync();
        var tenant = Guid.CreateVersion7();

        var definition = ProbeDefinition();
        db.RegisterDefinitions.Add(definition);
        var record = ProbeRecord(definition, tenant, "PRB-ITEST-0001");
        db.RegisterRecords.Add(record);
        await db.SaveChangesAsync();

        await db.Database.ExecuteSqlRawAsync("SAVEPOINT probe");
        var badStatus = () => db.Database.ExecuteSqlRawAsync(
            "UPDATE qams.register_record SET status = 'Bogus' WHERE id = {0}", record.Id);
        (await Assert.ThrowsAsync<PostgresException>(badStatus))
            .SqlState.Should().Be(CheckViolation, "status is fenced by ck_register_record_status_domain");
        await db.Database.ExecuteSqlRawAsync("ROLLBACK TO SAVEPOINT probe");

        db.RegisterRecords.Add(ProbeRecord(definition, tenant, "PRB-ITEST-0001"));
        var duplicate = () => db.SaveChangesAsync();
        ((await Assert.ThrowsAsync<DbUpdateException>(duplicate)).InnerException as PostgresException)!
            .SqlState.Should().Be(UniqueViolation, "one record number per client");
        await db.Database.ExecuteSqlRawAsync("ROLLBACK TO SAVEPOINT probe");
        db.ChangeTracker.Entries<RegisterRecord>().Where(e => e.State == EntityState.Added).ToList()
            .ForEach(e => e.State = EntityState.Detached);

        // Closing is an UPDATE of a row that is not yet frozen, so it goes through …
        record.Close(definition, Guid.CreateVersion7(), At, "Verified");
        await db.SaveChangesAsync();
        (await db.Database
                .SqlQueryRaw<int>(
                    "SELECT count(*)::int AS \"Value\" FROM qams.register_stage_change WHERE register_record_id = {0}", record.Id)
                .SingleAsync())
            .Should().Be(1, "the closing move is kept as history");

        // … and after it the row is immutable, whatever the application would do.
        await db.Database.ExecuteSqlRawAsync("SAVEPOINT closed");
        var tamper = () => db.Database.ExecuteSqlRawAsync(
            "UPDATE qams.register_record SET title = 'Tampered' WHERE id = {0}", record.Id);
        (await Assert.ThrowsAsync<PostgresException>(tamper))
            .SqlState.Should().Be(CheckViolation, "a closed register record is frozen");
        await db.Database.ExecuteSqlRawAsync("ROLLBACK TO SAVEPOINT closed");

        var delete = () => db.Database.ExecuteSqlRawAsync(
            "DELETE FROM qams.register_record WHERE id = {0}", record.Id);
        (await Assert.ThrowsAsync<PostgresException>(delete))
            .SqlState.Should().Be(CheckViolation, "a closed register record cannot be deleted");

        await tx.RollbackAsync();
    }

    [SkippableFact]
    public async Task The_database_refuses_a_link_to_a_nonconformance_that_is_not_this_clients_and_a_doubled_evidence_file()
    {
        Skip.IfNot(fx.Available, fx.Unavailable ?? "PostgreSQL unavailable");

        using var db = fx.CreateContext(out var ctx);
        ctx.Elevate();
        await using var tx = await db.Database.BeginTransactionAsync();
        var tenant = Guid.CreateVersion7();

        var definition = ProbeDefinition();
        db.RegisterDefinitions.Add(definition);
        var record = ProbeRecord(definition, tenant, "PRB-ITEST-0002");
        record.AttachEvidence(Guid.CreateVersion7(), "certificate.pdf", Guid.CreateVersion7(), At);
        db.RegisterRecords.Add(record);
        await db.SaveChangesAsync();

        await db.Database.ExecuteSqlRawAsync("SAVEPOINT probe");
        var dangling = () => db.Database.ExecuteSqlRawAsync(
            "UPDATE qams.register_record SET linked_nc_id = gen_random_uuid() WHERE id = {0}", record.Id);
        (await Assert.ThrowsAsync<PostgresException>(dangling))
            .SqlState.Should().Be("23503", "a record can only point at a nonconformance of its own client");
        await db.Database.ExecuteSqlRawAsync("ROLLBACK TO SAVEPOINT probe");

        var doubled = () => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO qams.register_evidence (id, tenant_id, file_id, file_name, added_by_user_id, added_at_utc, register_record_id) "
            + "SELECT gen_random_uuid(), tenant_id, file_id, 'again.pdf', added_by_user_id, added_at_utc, register_record_id "
            + "FROM qams.register_evidence WHERE register_record_id = {0}", record.Id);
        (await Assert.ThrowsAsync<PostgresException>(doubled))
            .SqlState.Should().Be(UniqueViolation, "one row per file per record");

        await tx.RollbackAsync();
    }
}
