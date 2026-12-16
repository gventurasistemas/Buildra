using DataBuildra.Core;
namespace DataBuildra.Adapters.SqlServer;
public static class SqlServerSnapshot
{
 public static string Render(string schema,string table,string sourceSql,string uniqueKey,string checksumColumn)
 { var target=$"{Identifier.Quote(schema)}.{Identifier.Quote(table)}"; var key=Identifier.Quote(uniqueKey); var hash=Identifier.Quote(checksumColumn); return $"SET XACT_ABORT ON; BEGIN TRY BEGIN TRANSACTION; UPDATE [target] SET [valid_to_utc]=SYSUTCDATETIME() FROM {target} [target] INNER JOIN ({sourceSql}) [source] ON [target].{key}=[source].{key} WHERE [target].[valid_to_utc] IS NULL AND [target].{hash}<>[source].{hash}; INSERT INTO {target} ({key}, {hash}, [valid_from_utc], [valid_to_utc], [is_deleted]) SELECT [source].{key}, [source].{hash}, SYSUTCDATETIME(), NULL, CAST(0 AS bit) FROM ({sourceSql}) [source] WHERE NOT EXISTS (SELECT 1 FROM {target} [target] WHERE [target].{key}=[source].{key} AND [target].[valid_to_utc] IS NULL AND [target].{hash}=[source].{hash}); COMMIT TRANSACTION; END TRY BEGIN CATCH IF XACT_STATE()<>0 ROLLBACK TRANSACTION; THROW; END CATCH;"; }
}
