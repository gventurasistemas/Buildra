using System.Collections.Immutable;
using DataBuildra.Core;

namespace DataBuildra.Advanced;

public static class AdvancedContract
{
    public static Version Version { get; } = new(1, 0);
}

public sealed record ContractColumn
{
    public ContractColumn(string name, string dataType, bool isNullable)
    {
        Name = Identifier.Require(name);
        DataType = string.IsNullOrWhiteSpace(dataType)
            ? throw new ArgumentException("A data type is required.", nameof(dataType))
            : dataType;
        IsNullable = isNullable;
    }

    public string Name { get; }
    public string DataType { get; }
    public bool IsNullable { get; }
}

public sealed record ModelContract(bool Enforced, IReadOnlyList<ContractColumn> Columns)
{
    public static ModelContract NotEnforced { get; } = new(false, []);
}

public sealed record ContractViolation(string Code, string Message, string? Column = null);

public static class ModelContractValidator
{
    public static ImmutableArray<ContractViolation> Validate(ModelContract contract, IReadOnlyList<ContractColumn> actual)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(actual);
        if (!contract.Enforced) return [];

        var expectedByName = contract.Columns.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);
        var actualByName = actual.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);
        var violations = ImmutableArray.CreateBuilder<ContractViolation>();

        foreach (var column in expectedByName.Values)
        {
            if (!actualByName.TryGetValue(column.Name, out var actualColumn))
            {
                violations.Add(new ContractViolation("missing_column", $"Required column '{column.Name}' is missing.", column.Name));
                continue;
            }

            if (!string.Equals(column.DataType, actualColumn.DataType, StringComparison.OrdinalIgnoreCase))
                violations.Add(new ContractViolation("type_mismatch", $"Column '{column.Name}' has incompatible type.", column.Name));
            if (!column.IsNullable && actualColumn.IsNullable)
                violations.Add(new ContractViolation("nullability_weakened", $"Column '{column.Name}' became nullable.", column.Name));
        }

        foreach (var column in actualByName.Values.Where(column => !expectedByName.ContainsKey(column.Name)))
            violations.Add(new ContractViolation("extra_column", $"Column '{column.Name}' is not declared by the contract.", column.Name));

        return violations.ToImmutable();
    }

    public static ImmutableArray<ContractViolation> BreakingChanges(ModelContract previous, ModelContract current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        var previousByName = previous.Columns.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);
        var currentByName = current.Columns.ToDictionary(column => column.Name, StringComparer.OrdinalIgnoreCase);
        var violations = ImmutableArray.CreateBuilder<ContractViolation>();

        foreach (var column in previousByName.Values)
        {
            if (!currentByName.TryGetValue(column.Name, out var currentColumn))
            {
                violations.Add(new ContractViolation("column_removed", $"Column '{column.Name}' was removed.", column.Name));
                continue;
            }

            if (!string.Equals(column.DataType, currentColumn.DataType, StringComparison.OrdinalIgnoreCase))
                violations.Add(new ContractViolation("type_changed", $"Column '{column.Name}' changed type.", column.Name));
            if (!column.IsNullable && currentColumn.IsNullable)
                violations.Add(new ContractViolation("nullability_weakened", $"Column '{column.Name}' became nullable.", column.Name));
        }

        return violations.ToImmutable();
    }
}

public sealed record ModelVersionDefinition(string Version, ModelContract Contract, DateOnly? DeprecationDate = null)
{
    public string Version { get; } = string.IsNullOrWhiteSpace(Version) ? throw new ArgumentException("A version is required.", nameof(Version)) : Version;
    public ModelContract Contract { get; } = Contract ?? throw new ArgumentNullException(nameof(Contract));
}

public sealed record VersionedModelDefinition(string Package, string Name, string LatestVersion, IReadOnlyList<ModelVersionDefinition> Versions)
{
    public string Package { get; } = Identifier.Require(Package);
    public string Name { get; } = Identifier.Require(Name);
    public string LatestVersion { get; } = string.IsNullOrWhiteSpace(LatestVersion) ? throw new ArgumentException("A latest version is required.", nameof(LatestVersion)) : LatestVersion;
}

public sealed record ResolvedModelVersion(ModelVersionDefinition Definition, bool IsDeprecated)
{
    public string Version => Definition.Version;
}

public static class ModelVersionResolver
{
    public static ResolvedModelVersion Resolve(VersionedModelDefinition definition, string? requestedVersion, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var selected = requestedVersion ?? definition.LatestVersion;
        var match = definition.Versions.SingleOrDefault(version => string.Equals(version.Version, selected, StringComparison.Ordinal));
        if (match is null) throw new BuildException($"Model version '{selected}' is not declared.");
        return new ResolvedModelVersion(match, match.DeprecationDate is { } date && date <= today);
    }
}

public enum ResourceAccess { Private, Protected, Public }

public sealed record GovernedModel(NodeId Id, string Group, ResourceAccess Access)
{
    public string Group { get; } = Identifier.Require(Group);
}

public sealed record ReferenceContext(string Package, string Group)
{
    public string Package { get; } = Identifier.Require(Package);
    public string Group { get; } = Identifier.Require(Group);
}

public sealed record AccessDecision(bool Allowed, string Reason);

public static class AccessPolicy
{
    public static AccessDecision Evaluate(ReferenceContext caller, GovernedModel model)
    {
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(model);
        var allowed = model.Access switch
        {
            ResourceAccess.Public => true,
            ResourceAccess.Protected => string.Equals(caller.Package, model.Id.Package, StringComparison.Ordinal),
            ResourceAccess.Private => string.Equals(caller.Group, model.Group, StringComparison.Ordinal)
                && string.Equals(caller.Package, model.Id.Package, StringComparison.Ordinal),
            _ => false
        };
        return new AccessDecision(allowed, allowed ? "allowed" : "access_denied");
    }
}

public enum ExposureKind { Dashboard, Notebook, Application, Analysis }

public sealed record ResourceOwner(string Name, string Email)
{
    public string Name { get; } = string.IsNullOrWhiteSpace(Name) ? throw new ArgumentException("An owner name is required.", nameof(Name)) : Name;
    public string Email { get; } = string.IsNullOrWhiteSpace(Email) ? throw new ArgumentException("An owner email is required.", nameof(Email)) : Email;
}

public sealed record ExposureDefinition(string Name, ExposureKind Kind, ResourceOwner Owner, Uri Url, IReadOnlyList<NodeId> DependsOn)
{
    public string Name { get; } = Identifier.Require(Name);
    public ResourceOwner Owner { get; } = Owner ?? throw new ArgumentNullException(nameof(Owner));
    public Uri Url { get; } = Url ?? throw new ArgumentNullException(nameof(Url));
}

public static class ExposureValidator
{
    public static ImmutableArray<ContractViolation> Validate(ExposureDefinition exposure, IReadOnlyCollection<NodeId> knownNodes)
    {
        ArgumentNullException.ThrowIfNull(exposure);
        ArgumentNullException.ThrowIfNull(knownNodes);
        var known = knownNodes.ToHashSet();
        return exposure.DependsOn.Where(node => !known.Contains(node))
            .Select(node => new ContractViolation("missing_dependency", $"Exposure dependency '{node.Value}' is not known."))
            .ToImmutableArray();
    }
}
