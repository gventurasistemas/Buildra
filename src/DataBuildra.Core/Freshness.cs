namespace DataBuildra.Core;

public enum FreshnessStatus { Fresh, Warn, Error, Unavailable }

public sealed record FreshnessPolicy
{
    public FreshnessPolicy(string loadedAtColumn, TimeSpan warnAfter, TimeSpan errorAfter, string timezone = "UTC")
    {
        LoadedAtColumn = Identifier.Require(loadedAtColumn);
        if (warnAfter < TimeSpan.Zero || errorAfter < warnAfter)
            throw new BuildException("Freshness thresholds must be non-negative and error_after must not precede warn_after.");
        if (!string.Equals(timezone, "UTC", StringComparison.OrdinalIgnoreCase))
            throw new BuildException("Only UTC source freshness is supported.");
        WarnAfter = warnAfter;
        ErrorAfter = errorAfter;
        Timezone = "UTC";
    }

    public string LoadedAtColumn { get; }
    public TimeSpan WarnAfter { get; }
    public TimeSpan ErrorAfter { get; }
    public string Timezone { get; }
}

public sealed record SourceDefinition(string Name, Relation Relation, FreshnessPolicy? Freshness = null, IReadOnlyList<string>? Columns = null, string? Owner = null)
{
    public string Name { get; } = string.IsNullOrWhiteSpace(Name) ? throw new BuildException("A source name is required.") : Name;
    public Relation Relation { get; } = Relation ?? throw new ArgumentNullException(nameof(Relation));
    public IReadOnlyList<string> Columns { get; } = (Columns ?? []).Select(Identifier.Require).ToArray();
}

public sealed record FreshnessResult(FreshnessStatus Status, DateTimeOffset? LoadedAtUtc, DateTimeOffset CheckedAtUtc, string Diagnostic)
{
    public static FreshnessResult Unavailable(DateTimeOffset checkedAtUtc, string diagnostic)
        => new(FreshnessStatus.Unavailable, null, RequireUtc(checkedAtUtc), string.IsNullOrWhiteSpace(diagnostic) ? "Source is unavailable." : diagnostic);

    internal static DateTimeOffset RequireUtc(DateTimeOffset value)
        => value.Offset == TimeSpan.Zero ? value : throw new BuildException("Freshness timestamps must be UTC.");
}

public static class FreshnessEvaluator
{
    public static FreshnessResult Evaluate(DateTimeOffset? loadedAtUtc, FreshnessPolicy policy, DateTimeOffset checkedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(policy);
        var checkedUtc = FreshnessResult.RequireUtc(checkedAtUtc);
        if (loadedAtUtc is null)
            return new(FreshnessStatus.Error, null, checkedUtc, "Source has no loaded_at value.");

        var loadedUtc = FreshnessResult.RequireUtc(loadedAtUtc.Value);
        if (loadedUtc > checkedUtc)
            return new(FreshnessStatus.Error, loadedUtc, checkedUtc, "Source loaded_at is in the future.");

        var age = checkedUtc - loadedUtc;
        var status = age >= policy.ErrorAfter ? FreshnessStatus.Error : age >= policy.WarnAfter ? FreshnessStatus.Warn : FreshnessStatus.Fresh;
        return new(status, loadedUtc, checkedUtc, status == FreshnessStatus.Fresh ? "Source is fresh." : $"Source age is {age}.");
    }
}
