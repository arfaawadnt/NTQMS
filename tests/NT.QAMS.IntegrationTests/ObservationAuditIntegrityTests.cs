using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NT.QAMS.Domain.ObservationAudits;
using NT.QAMS.SharedKernel.MultiTenancy;
using Xunit;

namespace NT.QAMS.IntegrationTests;

/// <summary>
/// Observation audits against a REAL PostgreSQL server: both tenant tables carry
/// FORCE RLS, the status is fenced by its CHECK domain, and the database itself
/// refuses counts that could not have been observed. EF InMemory enforces none of
/// these.
/// </summary>
[Collection("real-postgres")]
public sealed class ObservationAuditIntegrityTests(RealPostgresFixture fx)
{
    private const string UniqueViolation = "23505";
    private const string CheckViolation = "23514";

    private static ObservationAudit Probe(Guid tenant, string auditRef)
    {
        var audit = ObservationAudit.Record(
            auditRef, ObservationToolCatalog.Find(ObservationToolCatalog.HandHygiene)!, "ICU",
            new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 6), Guid.CreateVersion7(),
            [new ObservationCount("before-patient", 10, 8)], null);
        ((ITenantScoped)audit).TenantId = tenant;
        return audit;
    }

    [SkippableFact]
    public async Task Both_observation_tables_force_row_level_security()
    {
        Skip.IfNot(fx.Available, fx.Unavailable ?? "PostgreSQL unavailable");

        using var db = fx.CreateContext(out _);
        var flags = await db.Database
            .SqlQueryRaw<string>(
                "SELECT relname || ':' || relrowsecurity || ':' || relforcerowsecurity AS \"Value\" FROM pg_class c "
                + "JOIN pg_namespace n ON n.oid = c.relnamespace "
                + "WHERE n.nspname = 'qams' AND relname IN ('observation_audit', 'observation_line') ORDER BY relname")
            .ToListAsync();

        flags.Should().Equal("observation_audit:true:true", "observation_line:true:true");
    }

    [SkippableFact]
    public async Task The_database_refuses_a_bad_status_impossible_counts_and_a_duplicate_number()
    {
        Skip.IfNot(fx.Available, fx.Unavailable ?? "PostgreSQL unavailable");

        using var db = fx.CreateContext(out var ctx);
        ctx.Elevate();
        await using var tx = await db.Database.BeginTransactionAsync();
        var tenant = Guid.CreateVersion7();

        var audit = Probe(tenant, "OBS-ITEST-0001");
        db.ObservationAudits.Add(audit);
        await db.SaveChangesAsync();

        foreach (var (sql, why) in new[]
        {
            ("UPDATE qams.observation_audit SET status = 'Bogus' WHERE id = {0}", "status is fenced by its domain"),
            ("UPDATE qams.observation_audit SET compliant = opportunities + 1 WHERE id = {0}", "compliant cannot exceed opportunities"),
            ("UPDATE qams.observation_audit SET opportunities = 0, compliant = 0 WHERE id = {0}", "an audit observed something"),
            ("UPDATE qams.observation_line SET compliant = -1 WHERE observation_audit_id = {0}", "a line count is never negative"),
            ("UPDATE qams.observation_line SET compliant = opportunities + 1 WHERE observation_audit_id = {0}", "a line cannot exceed its opportunities"),
        })
        {
            await db.Database.ExecuteSqlRawAsync("SAVEPOINT probe");
            var act = () => db.Database.ExecuteSqlRawAsync(sql, audit.Id);
            (await Assert.ThrowsAsync<PostgresException>(act)).SqlState.Should().Be(CheckViolation, why);
            await db.Database.ExecuteSqlRawAsync("ROLLBACK TO SAVEPOINT probe");
        }

        await db.Database.ExecuteSqlRawAsync("SAVEPOINT probe");
        db.ObservationAudits.Add(Probe(tenant, "OBS-ITEST-0001"));
        var duplicate = () => db.SaveChangesAsync();
        ((await Assert.ThrowsAsync<DbUpdateException>(duplicate)).InnerException as PostgresException)!
            .SqlState.Should().Be(UniqueViolation, "one audit number per client");
        await db.Database.ExecuteSqlRawAsync("ROLLBACK TO SAVEPOINT probe");

        await tx.RollbackAsync();
    }
}
