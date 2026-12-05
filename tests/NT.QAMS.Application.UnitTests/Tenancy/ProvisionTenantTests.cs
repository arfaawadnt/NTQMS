using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NT.QAMS.Application.Tenancy.Commands;
using NT.QAMS.Domain.Tenancy;
using NT.QAMS.Infrastructure.Persistence;
using NT.QAMS.Infrastructure.Persistence.Interceptors;
using NT.QAMS.Infrastructure.Persistence.Outbox;
using NT.QAMS.SharedKernel.Primitives;
using Xunit;

namespace NT.QAMS.Application.UnitTests.Tenancy;

public class ProvisionTenantTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 22, 12, 0, 0, TimeSpan.Zero);

    private static AppDbContext NewContext()
    {
        var clock = new FixedClock(Now);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"provision-{Guid.NewGuid()}")
            .AddInterceptors(
                new AuditStampInterceptor(clock, new FakeCurrentUser()),
                new TenantStampInterceptor(new FakeCurrentTenant()),
                new OutboxInterceptor(clock))
            .Options;

        return new AppDbContext(options, new FakeCurrentTenant());
    }

    private static ProvisionTenantCommand Command(string identifier, string name) =>
        new(identifier, name, "admin@lab.test", "Lab Admin", "Str0ng-Initial-Pass!");

    [Fact]
    public async Task Provision_persists_tenant_admin_user_audit_stamps_and_outbox_event()
    {
        await using var db = NewContext();
        var handler = new ProvisionTenantHandler(db, new FakePasswordHasher(), new NT.QAMS.Infrastructure.Services.CurrentTenant());

        var id = await handler.Handle(
            Command("Amman-Central-Lab", "Amman Central Laboratory"),
            CancellationToken.None);

        var tenant = await db.Tenants.SingleAsync(t => t.Id == id);
        tenant.Slug.Value.Should().Be("amman-central-lab");
        tenant.Status.Should().Be(TenantStatus.Active);
        tenant.CreatedAtUtc.Should().Be(Now);
        tenant.CreatedBy.Should().Be("test-user");
        tenant.DomainEvents.Should().BeEmpty("the outbox interceptor drains events on save");

        // The transactional-outbox guarantee: the event rows exist with the
        // change (provisioning also seeds the five system roles and assigns the
        // administrator, each of which is its own auditable event).
        var outbox = await db.Set<OutboxEvent>()
            .SingleAsync(e => e.EventType.Contains(nameof(TenantProvisioned)));
        outbox.ProcessedAtUtc.Should().BeNull();
        outbox.Payload.Should().Contain("amman-central-lab");

        // The tenant admin is created atomically with the tenant.
        var admin = await db.Users.SingleAsync(u => u.TenantId == id);
        admin.Email.Should().Be("admin@lab.test");
        admin.Role.Should().Be(Domain.IdentityAccess.UserRole.TenantAdmin);
        admin.PasswordHash.Should().StartWith("hashed:");
    }

    [Fact]
    public async Task Provision_rejects_duplicate_identifier()
    {
        await using var db = NewContext();
        var handler = new ProvisionTenantHandler(db, new FakePasswordHasher(), new NT.QAMS.Infrastructure.Services.CurrentTenant());

        await handler.Handle(Command("acme-lab", "Acme 1"), CancellationToken.None);

        var duplicate = () => handler.Handle(Command("ACME-LAB", "Acme 2"), CancellationToken.None);

        (await duplicate.Should().ThrowAsync<DomainException>())
            .Which.Code.Should().Be("TENANT-005");
    }

    [Fact]
    public async Task Provisioning_with_a_menu_view_puts_the_new_client_on_it()
    {
        await using var db = NewContext();
        await NT.QAMS.Application.Navigation.SystemMenuViews.SeedAsync(db, CancellationToken.None);
        await db.SaveChangesAsync(CancellationToken.None);
        var handler = new ProvisionTenantHandler(db, new FakePasswordHasher(), new NT.QAMS.Infrastructure.Services.CurrentTenant());

        var id = await handler.Handle(
            Command("who-lab", "WHO Laboratory") with { MenuViewCode = "who" }, CancellationToken.None);

        var who = await db.MenuViews.SingleAsync(v => v.Code == "who");
        var navigation = await db.TenantNavigations.SingleAsync();
        navigation.ClientId.Should().Be(id);
        navigation.MenuViewId.Should().Be(who.Id);
    }

    [Fact]
    public async Task Provisioning_with_an_unknown_menu_view_creates_nothing()
    {
        await using var db = NewContext();
        var handler = new ProvisionTenantHandler(db, new FakePasswordHasher(), new NT.QAMS.Infrastructure.Services.CurrentTenant());

        var act = () => handler.Handle(
            Command("jci-lab", "JCI Laboratory") with { MenuViewCode = "jci" }, CancellationToken.None);

        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("MNV-021");
        (await db.Tenants.CountAsync()).Should().Be(0);
    }
}
