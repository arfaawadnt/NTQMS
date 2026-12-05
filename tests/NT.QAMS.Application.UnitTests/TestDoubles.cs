using NT.QAMS.Application.Abstractions;
using NT.QAMS.SharedKernel.Abstractions;

namespace NT.QAMS.Application.UnitTests;

public sealed class FakeCurrentTenant : ICurrentTenant
{
    public Guid? TenantId { get; set; }
    public bool IsResolved => TenantId.HasValue;
    public bool IsElevated { get; set; }
}

public sealed class FakeCurrentUser : ICurrentUser
{
    public Guid? UserId { get; set; } = Guid.CreateVersion7();
    public string? DisplayName { get; set; } = "test-user";
    public bool IsAuthenticated => UserId.HasValue;
    public NT.QAMS.Domain.IdentityAccess.UserRole? Role { get; set; } =
        NT.QAMS.Domain.IdentityAccess.UserRole.QualityManager;
}

public sealed class FixedClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; } = now;
}

public sealed class FakePasswordHasher : IPasswordHasher
{
    public string Hash(string password) => $"hashed:{password}";
    public bool Verify(string hash, string password) => hash == $"hashed:{password}";
}

public sealed class FakeRefGenerator : IReferenceNumberGenerator
{
    private long _value;
    public Task<string> NextAsync(Guid tenantId, string refType, CancellationToken ct) =>
        Task.FromResult($"{refType}-2026-{++_value:0000}");
}

/// <summary>A tenant user's resolved privileges: exactly the permission keys given.</summary>
public sealed class FakeUserPrivileges(params string[] permissions) : IUserPrivileges
{
    public bool IsResolved => true;
    public bool IsPlatformAdmin => false;
    public Guid? RoleId => null;
    public string? RoleName => null;
    public IReadOnlySet<string> Permissions { get; } = permissions.ToHashSet(StringComparer.Ordinal);
    public IReadOnlySet<Guid> AllowedBranchIds => new HashSet<Guid>();
    public IReadOnlySet<Guid> AllowedDepartmentIds => new HashSet<Guid>();
    public bool HasBranchRestriction => false;
    public bool HasDepartmentRestriction => false;
    public string? PreferredLanguage => null;
    public bool Has(string permissionKey) => Permissions.Contains(permissionKey);
    public bool CanAccessBranch(Guid? branchId) => true;
    public bool CanAccessDepartment(Guid? departmentId) => true;
}
