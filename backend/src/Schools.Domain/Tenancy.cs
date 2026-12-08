namespace Schools.Domain;

public static class Roles
{
    /// <summary>Runs the platform: creates schools, sees all of them.</summary>
    public const string PlatformOwner = "PlatformOwner";
    public const string SchoolAdmin = "SchoolAdmin";
    public const string Teacher = "Teacher";
    public const string Guardian = "Guardian";
}

/// <summary>Whose data the current request may touch.</summary>
public interface ICurrentTenant
{
    /// <summary>The signed-in user's school; null when nobody is signed in
    /// or the user is the platform owner.</summary>
    Guid? SchoolId { get; }

    /// <summary>True only for the platform owner, who is not limited to one school.</summary>
    bool SeesAllSchools { get; }
}

/// <summary>A fixed tenant, for background work, seeding and tests.</summary>
public sealed record FixedTenant(Guid? SchoolId, bool SeesAllSchools = false) : ICurrentTenant
{
    public static readonly FixedTenant Platform = new(null, true);
    public static readonly FixedTenant Nobody = new(null, false);
}
