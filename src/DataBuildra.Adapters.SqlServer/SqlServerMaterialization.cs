using DataBuildra.Core;

namespace DataBuildra.Adapters.SqlServer;

public sealed record SqlServerTableSwapPlan(string Target, string Staging, string Backup, string Sql);

public static class SqlServerMaterialization
{
    public static string Render(CompiledModel node, Guid runId) => node.Model.Materialization switch
    {
        Materialization.View => $"CREATE OR ALTER VIEW {node.Model.Relation.Sql} AS\n{node.Sql}",
        Materialization.Table => CreateTableSwapPlan(node, runId).Sql,
        Materialization.Incremental => node.Model.Incremental?.FullRefresh == true ? CreateTableSwapPlan(node with { Model = node.Model with { Materialization = Materialization.Table } }, runId).Sql : CreateIncrementalPlan(node, runId).Sql,
        Materialization.Ephemeral => string.Empty,
        _ => throw new BuildException("Unsupported materialization.")
    };

    public static SqlServerTableSwapPlan CreateTableSwapPlan(CompiledModel node, Guid runId)
    {
        if (runId == Guid.Empty)
            throw new ArgumentException("A run ID is required for table staging.", nameof(runId));

        var relation = node.Model.Relation;
        var target = relation.Sql;
        var baseName = relation.Name.Length > 88 ? relation.Name[..88] : relation.Name;
        var suffix = runId.ToString("N");
        var stagingName = Identifier.Require($"{baseName}__dbr_{suffix[..16]}");
        var backupName = Identifier.Require($"{baseName}__bak_{suffix[..16]}");
        var staging = $"{Identifier.Quote(relation.Schema)}.{Identifier.Quote(stagingName)}";
        var backup = $"{Identifier.Quote(relation.Schema)}.{Identifier.Quote(backupName)}";
        var targetObject = $"{relation.Schema}.{relation.Name}";
        var stagingObject = $"{relation.Schema}.{stagingName}";
        var backupObject = $"{relation.Schema}.{backupName}";
        var sql = $"""
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @lock_result int;
    EXEC @lock_result = sp_getapplock @Resource = N'databuildra:{targetObject}', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000;
    IF @lock_result < 0 THROW 51000, 'Could not acquire DataBuildra table lock.', 1;
    SELECT * INTO {staging} FROM (
{node.Sql}
    ) AS [databuildra_input];
    IF OBJECT_ID(N'{target}', N'U') IS NULL
        EXEC sp_rename N'{stagingObject}', N'{relation.Name}';
    ELSE
    BEGIN
        EXEC sp_rename N'{targetObject}', N'{backupName}';
        EXEC sp_rename N'{stagingObject}', N'{relation.Name}';
        DROP TABLE {backup};
    END;
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    IF OBJECT_ID(N'{staging}', N'U') IS NOT NULL DROP TABLE {staging};
    THROW;
END CATCH;
""";
        return new SqlServerTableSwapPlan(target, staging, backup, sql);
    }

    public static SqlServerTableSwapPlan CreateIncrementalPlan(CompiledModel node, Guid runId)
    {
        if (runId == Guid.Empty) throw new ArgumentException("A run ID is required for incremental staging.", nameof(runId));
        var config = node.Model.Incremental ?? IncrementalConfig.Append;
        if (config.Strategy is IncrementalStrategy.Upsert or IncrementalStrategy.DeleteInsert && config.UniqueKey.Count == 0)
            throw new BuildException("Incremental upsert/delete_insert requires unique_key.");
        if (config.UniqueKey.Any(string.IsNullOrWhiteSpace)) throw new BuildException("Incremental unique_key cannot contain empty columns.");
        var relation = node.Model.Relation;
        var target = relation.Sql;
        var baseName = relation.Name.Length > 88 ? relation.Name[..88] : relation.Name;
        var suffix = runId.ToString("N")[..16];
        var stagingName = Identifier.Require($"{baseName}__inc_{suffix}");
        var staging = $"{Identifier.Quote(relation.Schema)}.{Identifier.Quote(stagingName)}";
        var targetObject = $"{relation.Schema}.{relation.Name}";
        var stagingObject = $"{relation.Schema}.{stagingName}";
        var keys = string.Join(" AND ", config.UniqueKey.Select(key => $"[target].{Identifier.Quote(key)} = [source].{Identifier.Quote(key)}"));
        var mutation = config.Strategy switch
        {
            IncrementalStrategy.Append => $"INSERT INTO {target} SELECT * FROM {staging};",
            IncrementalStrategy.Upsert => $"DELETE [target] FROM {target} AS [target] INNER JOIN {staging} AS [source] ON {keys};\n    INSERT INTO {target} SELECT * FROM {staging};",
            IncrementalStrategy.DeleteInsert => $"DELETE [target] FROM {target} AS [target] INNER JOIN {staging} AS [source] ON {keys};\n    INSERT INTO {target} SELECT * FROM {staging};",
            _ => throw new BuildException("Unsupported incremental strategy.")
        };
        var sql = $"""
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @lock_result int;
    EXEC @lock_result = sp_getapplock @Resource = N'databuildra:{targetObject}', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000;
    IF @lock_result < 0 THROW 51000, 'Could not acquire DataBuildra incremental lock.', 1;
    IF OBJECT_ID(N'{target}', N'U') IS NULL
        SELECT * INTO {target} FROM (
{node.Sql}
        ) AS [databuildra_input];
    ELSE
    BEGIN
        SELECT * INTO {staging} FROM (
{node.Sql}
        ) AS [databuildra_input];
        {mutation}
        DROP TABLE {staging};
    END;
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    IF OBJECT_ID(N'{staging}', N'U') IS NOT NULL DROP TABLE {staging};
    THROW;
END CATCH;
""";
        return new SqlServerTableSwapPlan(target, staging, staging, sql);
    }
}
