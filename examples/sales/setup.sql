-- Run ONLY in a new disposable database named DataBuildraDemo.
IF DB_NAME() <> N'DataBuildraDemo' THROW 50001, 'Use DataBuildraDemo only.', 1;
IF SCHEMA_ID(N'buildra_raw') IS NULL EXEC(N'CREATE SCHEMA buildra_raw');
IF SCHEMA_ID(N'buildra_staging') IS NULL EXEC(N'CREATE SCHEMA buildra_staging');
IF SCHEMA_ID(N'buildra_analytics') IS NULL EXEC(N'CREATE SCHEMA buildra_analytics');
IF SCHEMA_ID(N'databuildra_quality') IS NULL EXEC(N'CREATE SCHEMA databuildra_quality');
IF OBJECT_ID(N'databuildra_quality.failure_counts', N'U') IS NULL
    CREATE TABLE databuildra_quality.failure_counts (
        recorded_at_utc datetime2(7) NOT NULL,
        model_name sysname NOT NULL,
        test_kind nvarchar(64) NOT NULL,
        failure_count bigint NOT NULL);
IF OBJECT_ID(N'buildra_raw.orders') IS NULL
BEGIN
    CREATE TABLE buildra_raw.orders (id int NOT NULL PRIMARY KEY, customer_id int NOT NULL, ordered_at date NOT NULL, amount decimal(12,2) NOT NULL);
    INSERT INTO buildra_raw.orders VALUES (1,101,'20260101',100.00),(2,101,'20260102',50.00),(3,102,'20260103',200.00);
END;
