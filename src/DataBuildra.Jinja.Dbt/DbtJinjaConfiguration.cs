using System.Collections.Immutable;
using DataBuildra.Core;

namespace DataBuildra.Jinja.Dbt;

public sealed record DbtJinjaConfigLayer(
    Materialization? Materialization = null,
    string? Database = null,
    string? Schema = null,
    string? Alias = null,
    ImmutableArray<string> UniqueKey = default,
    IncrementalStrategy? IncrementalStrategy = null,
    ImmutableHashSet<string>? Tags = null,
    bool? Enabled = null,
    ImmutableArray<string> PreHooks = default,
    ImmutableArray<string> PostHooks = default,
    string? OnSchemaChange = null)
{
    public ImmutableArray<string> UniqueKey { get; } = Normalize(UniqueKey, nameof(UniqueKey));
    public ImmutableHashSet<string> Tags { get; } = (Tags ?? ImmutableHashSet<string>.Empty).Select(Identifier.Require).ToImmutableHashSet(StringComparer.Ordinal);
    public ImmutableArray<string> PreHooks { get; } = Normalize(PreHooks, nameof(PreHooks));
    public ImmutableArray<string> PostHooks { get; } = Normalize(PostHooks, nameof(PostHooks));
    public string? Schema { get; } = Schema is null ? null : Identifier.Require(Schema);
    public string? Database { get; } = Database is null ? null : Identifier.Require(Database);
    public string? Alias { get; } = Alias is null ? null : Identifier.Require(Alias);
    public string? OnSchemaChange { get; } = OnSchemaChange is null ? null : RequireOnSchemaChange(OnSchemaChange);

    private static ImmutableArray<string> Normalize(ImmutableArray<string> values, string parameter) =>
        values.IsDefault ? [] : values.Select(value => string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Configuration value is required.", parameter) : value).ToImmutableArray();
    private static string RequireOnSchemaChange(string value) => value is "ignore" or "append_new_columns" or "sync_all_columns" or "fail" ? value : throw new ArgumentException("Unsupported on_schema_change.", nameof(value));
}

public sealed record DbtJinjaResolvedConfig(
    Materialization Materialization,
    string Schema,
    string? Database,
    string Alias,
    ImmutableArray<string> UniqueKey,
    IncrementalStrategy IncrementalStrategy,
    ImmutableHashSet<string> Tags,
    bool Enabled,
    ImmutableArray<string> PreHooks,
    ImmutableArray<string> PostHooks,
    string OnSchemaChange)
{
    public Model Apply(Model model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var relation = new Relation(Schema, Alias, Database);
        var incremental = Materialization == Materialization.Incremental ? new IncrementalConfig(UniqueKey, IncrementalStrategy) : null;
        return model with { Relation = relation, Materialization = Materialization, Incremental = incremental, Tags = Tags, PreHooks = PreHooks, PostHooks = PostHooks };
    }
}

public static class DbtJinjaConfigResolver
{
    public static DbtJinjaResolvedConfig Resolve(Relation relation, IEnumerable<DbtJinjaConfigLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(relation);
        ArgumentNullException.ThrowIfNull(layers);
        var materialization = Materialization.View;
        var schema = relation.Schema;
        var database = relation.Database;
        var alias = relation.Name;
        ImmutableArray<string> uniqueKey = [];
        var incrementalStrategy = IncrementalStrategy.Append;
        var tags = ImmutableHashSet<string>.Empty.WithComparer(StringComparer.Ordinal);
        var enabled = true;
        ImmutableArray<string> preHooks = [];
        ImmutableArray<string> postHooks = [];
        var onSchemaChange = "ignore";
        foreach (var layer in layers)
        {
            ArgumentNullException.ThrowIfNull(layer);
            materialization = layer.Materialization ?? materialization;
            schema = layer.Schema ?? schema;
            database = layer.Database ?? database;
            alias = layer.Alias ?? alias;
            if (!layer.UniqueKey.IsDefaultOrEmpty) uniqueKey = layer.UniqueKey;
            incrementalStrategy = layer.IncrementalStrategy ?? incrementalStrategy;
            tags = tags.Union(layer.Tags);
            enabled = layer.Enabled ?? enabled;
            if (!layer.PreHooks.IsDefaultOrEmpty) preHooks = layer.PreHooks;
            if (!layer.PostHooks.IsDefaultOrEmpty) postHooks = layer.PostHooks;
            onSchemaChange = layer.OnSchemaChange ?? onSchemaChange;
        }
        if (materialization != Materialization.Incremental && (!uniqueKey.IsDefaultOrEmpty || incrementalStrategy != IncrementalStrategy.Append)) throw new BuildException("Incremental configuration requires materialized='incremental'.");
        if (materialization == Materialization.Incremental && incrementalStrategy is IncrementalStrategy.Upsert or IncrementalStrategy.DeleteInsert && uniqueKey.IsDefaultOrEmpty) throw new BuildException("Incremental upsert/delete_insert requires unique_key.");
        return new(materialization, schema, database, alias, uniqueKey, incrementalStrategy, tags, enabled, preHooks, postHooks, onSchemaChange);
    }
}
