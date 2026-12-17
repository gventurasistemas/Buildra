using System.Collections.Immutable;
using DataBuildra.Adapters.Abstractions;
using DataBuildra.Advanced;
using DataBuildra.Core;

namespace DataBuildra.Engine;

public static class ProcedureBuildAction
{
    public static BuildActionNode Create(string name, IDataBuildraAdapter adapter, ProcedureDefinition definition,
        ImmutableDictionary<string, TypedValue> arguments, AdvancedExecutionPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var dependencies = definition.Dependencies.ToImmutableArray();
        var names = dependencies.Select(static node => node.Value).ToImmutableArray();
        return new BuildActionNode(name, names, async token =>
        {
            await ProcedureExecutor.ExecuteAsync(adapter, definition, arguments, policy, dependencies, token);
        });
    }
}
