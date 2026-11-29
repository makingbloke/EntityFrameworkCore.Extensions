// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using DotDoc.EntityFrameworkCore.Extensions.Execute;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.Data;

/// <summary>
/// Database Utilities.
/// </summary>
public static class DatabaseUtils
{
    #region public constants

    /// <summary>
    /// The environment variable holding the SQLite connection string for the tests.
    /// </summary>
    public const string SqliteConnectionStringVariable = "DOTDOC_EFCORE_TESTS_SQLITE";

    /// <summary>
    /// The environment variable holding the SQL Server connection string for the tests.
    /// </summary>
    public const string SqlServerConnectionStringVariable = "DOTDOC_EFCORE_TESTS_SQLSERVER";

    /// <summary>
    /// The name of the test database (the SQLite file name; see <see cref="GetSqlServerTestDatabaseName"/> for SQL Server).
    /// </summary>
    public const string SqliteTestDatabaseFileName = "DotDocEFCoreTests_.db";

    /// <summary>
    /// The prefix of each test's SQL Server database name.
    /// </summary>
    public const string SqlServerTestDatabaseNamePrefix = "DotDocEFCoreTests_";

    #endregion public constants

    #region private fields

    /// <summary>
    /// The current test's SQL Server database, if it has used one, so it can be dropped afterwards.
    /// </summary>
    private static string? _sqlServerTestDatabaseName;

    #endregion private fields

    #region public methods

    /// <summary>
    /// Create a test database.
    /// </summary>
    /// <param name="testContext">The MSTest test context, for the test's temporary directory (SQLite) and cancellation token.</param>
    /// <param name="databaseType">The type of database to create.</param>
    /// <param name="createNew">
    /// Create new database (default true). If false, an existing database is used as it is; on SQL Server a missing database is still created.
    /// </param>
    /// <param name="customConfigurationActions">Custom Configuration Actions (optional).</param>
    /// <param name="customModelCreationActions">Custom Model Creation Actions (optional).</param>
    /// <param name="customConventionActions">Custom Convention Actions, for model-wide configuration such as DefaultTypeMapping (optional).</param>
    /// <param name="useFreeTextSearch">Whether the context calls UseFreeTextSearchExtensions (default false).</param>
    /// <returns>An instance of <see cref="Context"/> for the database.</returns>
    public static async Task<Context> OpenDatabaseAsync(
        TestContext testContext,
        string databaseType,
        bool createNew = true,
        Action<DbContextOptionsBuilder>? customConfigurationActions = null,
        Action<ModelBuilder>? customModelCreationActions = null,
        Action<ModelConfigurationBuilder>? customConventionActions = null,
        bool useFreeTextSearch = false)
    {
        CancellationToken cancellationToken = testContext.CancellationToken;
        Context context;

        switch (databaseType)
        {
            case DatabaseTypes.Sqlite:
                context = new(
                    databaseType,
                    GetConnectionString(testContext, databaseType),
                    customConfigurationActions,
                    customModelCreationActions,
                    customConventionActions,
                    useFreeTextSearch);

                if (createNew)
                {
                    await context.Database.EnsureDeletedAsync(cancellationToken).ConfigureAwait(false);
                    await context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);

                    await SqliteInitialiseFreeTextAsync(context, cancellationToken).ConfigureAwait(false);
                }

                break;

            case DatabaseTypes.SqlServer:
                context = new(
                    databaseType,
                    GetConnectionString(testContext, databaseType),
                    customConfigurationActions,
                    customModelCreationActions,
                    customConventionActions,
                    useFreeTextSearch);

                // The full text catalog and index are in the model (see Context.OnModelCreating), so EnsureCreated creates them.
                if (createNew)
                {
                    await context.Database.EnsureDeletedAsync(cancellationToken).ConfigureAwait(false);
                }

                // Without createNew the database is still created if it's missing, as SQL Server (unlike SQLite) can't connect to a database
                // that doesn't exist. If it's there, this is a single existence check.
                await context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);

                break;

            default:
                throw new UnsupportedDatabaseTypeException();
        }

        return context;
    }

    /// <summary>
    /// Get the connection string for a test database.
    /// </summary>
    /// <param name="testContext">
    /// The MSTest test context. The SQLite database is a file in its <see cref="TestContext.TestTempDirectory"/>, and the SQL Server database
    /// is named after the test (see <see cref="GetSqlServerTestDatabaseName"/>).
    /// </param>
    /// <param name="databaseType">The type of database.</param>
    /// <returns>The connection string.</returns>
    /// <exception cref="AssertInconclusiveException">The database's tests are turned off.</exception>
    public static string GetConnectionString(TestContext testContext, string databaseType)
    {
        ArgumentNullException.ThrowIfNull(testContext);

        switch (databaseType)
        {
            case DatabaseTypes.Sqlite:
                return GetSqliteConnectionString(Path.Combine(testContext.TestTempDirectory!, SqliteTestDatabaseFileName));

            case DatabaseTypes.SqlServer:
                AssertDatabaseEnabledCore(DatabaseTypes.SqlServer);
                return GetSqlServerConnectionString(GetSqlServerTestDatabaseName(testContext));

            default:
                throw new UnsupportedDatabaseTypeException();
        }
    }

    /// <summary>
    /// Get the name of a test's SQL Server database: <see cref="SqlServerTestDatabaseNamePrefix"/> followed by the test method's name and, for a
    /// test with data rows, <c>_#</c> and the number of its data row (counting from 1, in the order they're declared in).
    /// </summary>
    /// <param name="testContext">The MSTest test context.</param>
    /// <returns>The database name, e.g. <c>DotDocEFCoreTests_ExecuteDeleteGetCountAsync_Where_DeletesOnlyMatchingRowsAndReturnsCount_#4</c>.</returns>
    /// <exception cref="InvalidOperationException">The test method or its data row can't be found, or one of its data rows has no DisplayName.</exception>
    /// <remarks>
    /// Each test (and data row) has its own database, so a database kept after a failed test is that test's, and two tests never share one.
    /// The data rows of a test that gets them from <see cref="DynamicDataAttribute"/> share one database.
    /// </remarks>
    public static string GetSqlServerTestDatabaseName(TestContext testContext)
    {
        ArgumentNullException.ThrowIfNull(testContext);

        int? dataRowNumber = GetDataRowNumber(testContext);

        return dataRowNumber is null
            ? $"{SqlServerTestDatabaseNamePrefix}{testContext.TestName}"
            : $"{SqlServerTestDatabaseNamePrefix}{testContext.TestName}_#{dataRowNumber}";
    }

    /// <summary>
    /// Drop the test's SQL Server database if the test used one and passed. A failed test's database is kept, so it can be looked at.
    /// </summary>
    /// <param name="testContext">The MSTest test context.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    public static async Task DropSqlServerTestDatabaseAsync(TestContext testContext)
    {
        ArgumentNullException.ThrowIfNull(testContext);

        string? databaseName = _sqlServerTestDatabaseName;
        _sqlServerTestDatabaseName = null;

        if (databaseName is null || testContext.CurrentTestOutcome != UnitTestOutcome.Passed)
        {
            return;
        }

        // EnsureDeleted clears the connection pools and closes any open connections before dropping the database.
        using Context context = new(DatabaseTypes.SqlServer, GetSqlServerConnectionString(databaseName));
        await context.Database.EnsureDeletedAsync(testContext.CancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Get a connection string for a test that only builds the model or generates SQL (e.g. with ToQueryString), and never opens a connection.
    /// </summary>
    /// <param name="databaseType">The type of database.</param>
    /// <returns>The connection string.</returns>
    /// <remarks>The test runs even if the database's tests are turned off, as it doesn't need the database.</remarks>
    public static string GetDummyConnectionString(string databaseType)
    {
        return databaseType switch
        {
            DatabaseTypes.Sqlite => "Data Source=:memory:",
            DatabaseTypes.SqlServer => "Server=localhost;Initial Catalog=Dummy",
            _ => throw new UnsupportedDatabaseTypeException()
        };
    }

    /// <summary>
    /// Check if a database's tests are turned on (its connection string variable is set).
    /// </summary>
    /// <param name="databaseType">The type of database.</param>
    /// <returns><see langword="true"/> if the database's tests are turned on, otherwise <see langword="false"/>.</returns>
    public static bool IsDatabaseEnabled(string databaseType)
    {
        string variable = databaseType switch
        {
            DatabaseTypes.Sqlite => SqliteConnectionStringVariable,
            DatabaseTypes.SqlServer => SqlServerConnectionStringVariable,
            _ => throw new UnsupportedDatabaseTypeException()
        };

        return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(variable));
    }

    /// <summary>
    /// End the test as inconclusive if a database's tests are turned off.
    /// </summary>
    /// <param name="testContext">The MSTest test context.</param>
    /// <param name="databaseType">The type of database.</param>
    /// <exception cref="AssertInconclusiveException">The database's tests are turned off.</exception>
    /// <remarks>
    /// Call this before an Assert.Throws whose action opens the database. Otherwise the Assert.Throws catches the inconclusive exception as
    /// the wrong exception, and the test fails.
    /// </remarks>
    public static void AssertDatabaseEnabled(TestContext testContext, string databaseType)
    {
        ArgumentNullException.ThrowIfNull(testContext);

        AssertDatabaseEnabledCore(databaseType);
    }

    /// <summary>
    /// Get a SQLite connection string for a database.
    /// </summary>
    /// <param name="dataSource">The path to the database.</param>
    /// <returns>The connection string.</returns>
    /// <exception cref="AssertInconclusiveException">The SQLite tests are turned off.</exception>
    public static string GetSqliteConnectionString(string dataSource)
    {
        string? setting = Environment.GetEnvironmentVariable(SqliteConnectionStringVariable);

        if (string.IsNullOrEmpty(setting))
        {
            Assert.Inconclusive($"The SQLite tests are turned off.");
        }

        return new SqliteConnectionStringBuilder(setting)
        {
            DataSource = dataSource
        }.ToString();
    }

    /// <summary>
    /// Get a SQL Server connection string for a database.
    /// </summary>
    /// <param name="initialCatalog">The database name.</param>
    /// <returns>The connection string.</returns>
    /// <exception cref="AssertInconclusiveException">The SQL Server tests are turned off.</exception>
    public static string GetSqlServerConnectionString(string initialCatalog)
    {
        string? setting = Environment.GetEnvironmentVariable(SqlServerConnectionStringVariable);

        if (string.IsNullOrEmpty(setting))
        {
            Assert.Inconclusive($"The SQL Server tests are turned off.");
        }

        return new SqlConnectionStringBuilder(setting)
        {
            InitialCatalog = initialCatalog,
        }.ToString();
    }

    /// <summary>
    /// Create multiple records in the TestTable1 database table.
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="value">The value to insert into the TestField field.</param>
    /// <param name="count">The number of records to create.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    public static async Task CreateTestTableEntriesAsync(Context context, string value, int count, CancellationToken cancellationToken)
    {
        for (int i = 0; i < count; i++)
        {
            TestTable1 testTable1 = new() { TestField = value };
            context.Add(testTable1);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Create an entry in the FreeText table(s).
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="value">The value to insert.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    public static async Task CreateTestFreeTextTableEntryAsync(Context context, string value, CancellationToken cancellationToken)
    {
        switch (context.DatabaseType)
        {
            case DatabaseTypes.Sqlite:
                await SqliteCreateTestFreeTextTableEntryAsync(context, value, cancellationToken).ConfigureAwait(false);
                break;

            case DatabaseTypes.SqlServer:
                await SqlServerCreateTestFreeTextTableEntryAsync(context, value, cancellationToken).ConfigureAwait(false);
                break;

            default:
                throw new UnsupportedDatabaseTypeException();
        }
    }

    #endregion public methods

    #region private methods

    /// <summary>
    /// End the test as inconclusive if a database's tests are turned off.
    /// </summary>
    /// <param name="databaseType">The type of database.</param>
    /// <exception cref="AssertInconclusiveException">The database's tests are turned off.</exception>
    private static void AssertDatabaseEnabledCore(string databaseType)
    {
        if (!IsDatabaseEnabled(databaseType))
        {
            Assert.Inconclusive(databaseType == DatabaseTypes.Sqlite ? "The SQLite tests are turned off." : "The SQL Server tests are turned off.");
        }
    }

    /// <summary>
    /// Get the number of a test's data row, counting from 1 in the order the <see cref="DataRowAttribute"/>s are declared in.
    /// </summary>
    /// <param name="testContext">The MSTest test context.</param>
    /// <returns>The data row number, or <see langword="null"/> if the test has no data rows.</returns>
    /// <exception cref="InvalidOperationException">The test method or its data row can't be found, or one of its data rows has no DisplayName.</exception>
    private static int? GetDataRowNumber(TestContext testContext)
    {
        MethodInfo method = typeof(DatabaseUtils).Assembly.GetType(testContext.FullyQualifiedTestClassName)?.GetMethod(testContext.TestName)
            ?? throw new InvalidOperationException($"The test method {testContext.FullyQualifiedTestClassName}.{testContext.TestName} wasn't found.");

        // MSTest doesn't give the test the data row's index, so the row is found by its display name, which every data row in this project has
        // and is unique within its test. Reflection returns the attributes in the order they're declared in, so the number matches the row's
        // place in the source.
        DataRowAttribute[] dataRows = [.. method.GetCustomAttributes<DataRowAttribute>()];

        if (dataRows.Length == 0)
        {
            return null;
        }

        if (dataRows.Any(dataRow => string.IsNullOrEmpty(dataRow.DisplayName)))
        {
            throw new InvalidOperationException($"A data row of {testContext.FullyQualifiedTestClassName}.{testContext.TestName} has no DisplayName. A value is needed to create the database name.");
        }

        int index = Array.FindIndex(dataRows, dataRow => dataRow.DisplayName == testContext.TestDisplayName);

        return index >= 0
            ? index + 1
            : throw new InvalidOperationException($"The data row of {testContext.TestDisplayName} wasn't found.");
    }

    /// <summary>
    /// Initialise the SQLite FreeText tables.
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    private static async Task SqliteInitialiseFreeTextAsync(Context context, CancellationToken cancellationToken)
    {
        string sql =
@$"
DROP TABLE IF EXISTS {Context.TestFreeTextTableName};

CREATE VIRTUAL TABLE {Context.TestFreeTextTableName} USING FTS5 (
    {nameof(FreeText.FreeTextField)},
    tokenize = 'unicode61 remove_diacritics 2'
);

DROP TABLE IF EXISTS {Context.TestFreeTextStemmingTableName};

CREATE VIRTUAL TABLE {Context.TestFreeTextStemmingTableName} USING FTS5 (
    {nameof(FreeText.FreeTextField)},
    tokenize = 'porter unicode61 remove_diacritics 2'
);";

        await context.Database.ExecuteNonQueryAsync(sql, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Create an entry in SQLite FreeText table(s).
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="value">The value to insert.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    private static async Task SqliteCreateTestFreeTextTableEntryAsync(Context context, string value, CancellationToken cancellationToken)
    {
        FreeText freeText = new() { FreeTextField = value };

        await context.TestFreeText.AddAsync(freeText, cancellationToken).ConfigureAwait(false);
        await context.TestFreeTextStemming.AddAsync(freeText, cancellationToken).ConfigureAwait(false);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Create an entry in a SQL Server FreeText table.
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="value">The value to insert.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    private static async Task SqlServerCreateTestFreeTextTableEntryAsync(Context context, string value, CancellationToken cancellationToken)
    {
        FreeText freeText = new() { FreeTextField = value };

        await context.TestFreeText.AddAsync(freeText, cancellationToken).ConfigureAwait(false);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Wait for SQL Server (maximum 30 seconds) to update the full text catalog otherwise when we query the entry just written will not be found.
        // Obviously, we do not need to do this in a real scenario as the full text catalog will be updated in the background.
        const int maxRetries = 300;
        const int millisecondsDelay = 100;

        bool finished = false;
        for (int i = 0; i < maxRetries; i++)
        {
            await Task.Delay(millisecondsDelay, cancellationToken).ConfigureAwait(false);

            if (await GetFullTextPendingChangesAsync(context, cancellationToken).ConfigureAwait(false) == 0)
            {
                finished = true;
                break;
            }
        }

        if (!finished)
        {
            throw new InvalidOperationException("Timeout waiting for full text catalog update.");
        }
    }

    /// <summary>
    /// Get the number of changes to the test free text table that are still waiting to be added to its full text index.
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number of pending changes.</returns>
    /// <exception cref="InvalidOperationException">Table or full text index is missing.</exception>
    private static async Task<int> GetFullTextPendingChangesAsync(Context context, CancellationToken cancellationToken)
    {
        // The status of the full text catalog can't be used: it's still idle after the insert commits, until the background
        // process picks up the change and starts a crawl. The pending changes count includes the change as soon as it commits.
        // OBJECTPROPERTYEX returns NULL if the table or its full text index isn't found.
        string sql = $"SELECT CAST(OBJECTPROPERTYEX(OBJECT_ID('{Context.TestFreeTextTableName}'), 'TableFulltextPendingChanges') AS int)";
        int? pendingChanges = await context.Database.ExecuteScalarAsync<int?>(sql, cancellationToken).ConfigureAwait(false);

        if (!pendingChanges.HasValue)
        {
            throw new InvalidOperationException("Table or full text index is missing.");
        }

        return pendingChanges.Value;
    }

    #endregion private methods
}
