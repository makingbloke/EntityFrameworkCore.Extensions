// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.CaseInsensitivity;
using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using DotDoc.EntityFrameworkCore.Extensions.Execute;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Data;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Diagnostics.CodeAnalysis;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.CaseInsensitivity;

/// <summary>
/// Tests for the UseSqliteNoCaseReplacement extension.
/// </summary>
[TestClass]
public class CaseInsensitivityTests
{
    #region private fields

    /// <summary>
    /// The MSTest <see cref="TestContext"/> for the current test.
    /// </summary>
    private readonly TestContext _testContext;

    #endregion private fields

    #region public constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="CaseInsensitivityTests"/> class.
    /// </summary>
    /// <param name="testContext">The MSTest test context.</param>
    public CaseInsensitivityTests(TestContext testContext)
    {
        this._testContext = testContext;
    }

    #endregion public constructors

    #region UseSqliteNoCaseReplacement tests

    /// <summary>
    /// Test UseSqliteNoCaseReplacement with a Null DbContextOptionsBuilder OptionsBuilder parameter.
    /// </summary>
    [TestMethod]
    public void UseSqliteNoCaseReplacement_NullOptionsBuilder_ThrowsArgumentNullException()
    {
        // ARRANGE
        DbContextOptionsBuilder optionsBuilder = null!;

        // ACT / ASSERT
        Assert.ThrowsExactly<ArgumentNullException>(() => optionsBuilder.UseSqliteNoCaseReplacement(), "Unexpected exception");
    }

    /// <summary>
    /// Test UseSqliteNoCaseReplacement with an unsupported database type.
    /// </summary>
    /// <remarks>The exception is thrown when the context is configured, so no database is needed.</remarks>
    [TestMethod]
    public void UseSqliteNoCaseReplacement_SqlServer_ThrowsUnsupportedDatabaseTypeException()
    {
        // ARRANGE
        using Context context = new(
            DatabaseTypes.SqlServer,
            DatabaseUtils.GetDummyConnectionString(DatabaseTypes.SqlServer),
            customConfigurationActions: optionsBuilder => optionsBuilder.UseSqliteNoCaseReplacement());

        // ACT / ASSERT
        Assert.ThrowsExactly<UnsupportedDatabaseTypeException>(() => context.Model, "Unexpected exception");
    }

    /// <summary>
    /// Test UseSqliteNoCaseReplacement is case insensitive but accent sensitive (matching SQL Server Latin1_General_100_CI_AS_SC_UTF8).
    /// </summary>
    /// <param name="originalValue">The value stored in the database.</param>
    /// <param name="searchValue">The value to search for.</param>
    /// <param name="expectedCount">The expected number of matching records.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow("\u00E1\u00E1\u00E1", "\u00C1\u00C1\u00C1", 1, DisplayName = "CaseAndAccents Accented lower case matches accented upper case")]
    [DataRow("\u00E1\u00E1\u00E1", "AAA", 0, DisplayName = "CaseAndAccents Accented does not match unaccented")]
    [DataRow("aaa", "\u00C1\u00C1\u00C1", 0, DisplayName = "CaseAndAccents Unaccented does not match accented")]
    [DataRow("abc", "ABC", 1, DisplayName = "CaseAndAccents ASCII lower case matches upper case")]
    [DataRow("\u00E6\u00F8\u00E5", "\u00C6\u00D8\u00C5", 1, DisplayName = "CaseAndAccents Non-ASCII lower case matches upper case")]
    [DataRow("\uFF21\uFF22\uFF23", "abc", 1, DisplayName = "CaseAndAccents Full width matches half width")]
    public async Task UseSqliteNoCaseReplacement_CaseAndAccents_IgnoresCaseNotAccents(string originalValue, string searchValue, int expectedCount)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.Sqlite,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseSqliteNoCaseReplacement())
            .ConfigureAwait(false);

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 1, this._testContext.CancellationToken).ConfigureAwait(false);

        // ACT
        List<TestTable1> results = await context.TestTable1
            .Where(e => EF.Functions.Collate(e.TestField, SqliteUnicodeFunctionNames.NoCaseCollation) == searchValue)
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.HasCount(expectedCount, results, "Invalid record count");
    }

    /// <summary>
    /// Test UseSqliteNoCaseReplacement when the connection is opened synchronously.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The replacements are registered when the first command on the connection is created (the interceptor's CommandCreated), so this checks
    /// a context that only runs commands synchronously. The data is created with a different context, so the context being tested has never
    /// run a command asynchronously (on SQLite, OpenDatabaseAsync with createNew: false runs no commands).
    /// </remarks>
    [TestMethod]
    [SuppressMessage("Major Code Smell", "S6966:Awaitable method should be used", Justification = "The query must run synchronously, as that's what is being tested.")]
    public async Task UseSqliteNoCaseReplacement_ConnectionOpenedSynchronously_RegistersReplacements()
    {
        // ARRANGE
        string originalValue = "ááá";
        string searchValue = "ÁÁÁ";

        using (Context createContext = await DatabaseUtils.OpenDatabaseAsync(this._testContext, DatabaseTypes.Sqlite).ConfigureAwait(false))
        {
            await DatabaseUtils.CreateTestTableEntriesAsync(createContext, originalValue, 1, this._testContext.CancellationToken).ConfigureAwait(false);
        }

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.Sqlite,
            createNew: false,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseSqliteNoCaseReplacement())
            .ConfigureAwait(false);

        // ACT
        List<TestTable1> results = context.TestTable1
            .Where(e => EF.Functions.Collate(e.TestField, SqliteUnicodeFunctionNames.NoCaseCollation) == searchValue)
            .ToList();

        // ASSERT
        Assert.HasCount(1, results, "Invalid record count");
    }

    /// <summary>
    /// Test UseSqliteNoCaseReplacement sorts case insensitively, including non-ASCII characters.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>The built-in SQLite NOCASE collation only handles ASCII characters, so it would sort "Éclair" after "Zebra".</remarks>
    [TestMethod]
    public async Task UseSqliteNoCaseReplacement_OrderBy_SortsIgnoringCase()
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.Sqlite,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseSqliteNoCaseReplacement())
            .ConfigureAwait(false);

        await DatabaseUtils.CreateTestTableEntriesAsync(context, "Zebra", 1, this._testContext.CancellationToken).ConfigureAwait(false);
        await DatabaseUtils.CreateTestTableEntriesAsync(context, "Éclair", 1, this._testContext.CancellationToken).ConfigureAwait(false);
        await DatabaseUtils.CreateTestTableEntriesAsync(context, "apple", 1, this._testContext.CancellationToken).ConfigureAwait(false);

        string expectedOrder = "apple,Éclair,Zebra";

        // ACT
        List<string> results = await context.TestTable1
            .OrderBy(e => EF.Functions.Collate(e.TestField, SqliteUnicodeFunctionNames.NoCaseCollation))
            .Select(e => e.TestField)
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(expectedOrder, string.Join(",", results), "Invalid sort order");
    }

    /// <summary>
    /// Test a unique index on a NOCASE column treats values SQL Server's collation sees as equal as duplicates: an expansion (such as ß
    /// and ss) and a value with trailing spaces.
    /// </summary>
    /// <param name="firstValue">The value inserted first.</param>
    /// <param name="secondValue">The value inserted second, which the index treats as a duplicate.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow("straße", "STRASSE", DisplayName = "UniqueIndex ß and SS")]
    [DataRow("Æble", "aeble", DisplayName = "UniqueIndex Æ and ae")]
    [DataRow("œuvre", "OEUVRE", DisplayName = "UniqueIndex œ and OE")]
    [DataRow("abc", "ABC ", DisplayName = "UniqueIndex trailing spaces")]
    public async Task UseSqliteNoCaseReplacement_UniqueIndex_RejectsEquivalentDuplicate(string firstValue, string secondValue)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.Sqlite,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseSqliteNoCaseReplacement())
            .ConfigureAwait(false);

        const string createTableSql = $"CREATE TABLE UniqueNoCase (Name TEXT COLLATE {SqliteUnicodeFunctionNames.NoCaseCollation} UNIQUE)";

        await context.Database.ExecuteSqlRawAsync(createTableSql, this._testContext.CancellationToken).ConfigureAwait(false);
        await context.Database.ExecuteSqlAsync($"INSERT INTO UniqueNoCase (Name) VALUES ({firstValue})", this._testContext.CancellationToken).ConfigureAwait(false);

        // ACT / ASSERT
        SqliteException exception = await Assert.ThrowsExactlyAsync<SqliteException>(() => context.Database.ExecuteSqlAsync($"INSERT INTO UniqueNoCase (Name) VALUES ({secondValue})", this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);

        Assert.AreEqual(SQLitePCL.raw.SQLITE_CONSTRAINT_UNIQUE, exception.SqliteExtendedErrorCode, "Unexpected error code");
    }

    /// <summary>
    /// Test UseSqliteNoCaseReplacement with a Null SqliteConnection connection parameter.
    /// </summary>
    [TestMethod]
    public void UseSqliteNoCaseReplacement_NullConnection_ThrowsArgumentNullException()
    {
        // ARRANGE
        SqliteConnection connection = null!;

        // ACT / ASSERT
        Assert.ThrowsExactly<ArgumentNullException>(() => connection.UseSqliteNoCaseReplacement(), "Unexpected exception");
    }

    /// <summary>
    /// Test UseSqliteNoCaseReplacement on a SqliteConnection used without EF Core registers the collation and functions.
    /// </summary>
    [TestMethod]
    public void UseSqliteNoCaseReplacement_ConnectionWithoutEfCore_RegistersReplacements()
    {
        // ARRANGE
        using SqliteConnection connection = new(DatabaseUtils.GetSqliteConnectionString(Path.Combine(this._testContext.TestTempDirectory!, "NoCase.db")));

        // ACT
        connection.UseSqliteNoCaseReplacement();
        connection.Open();

        // ASSERT
        AssertNoCaseReplacementsRegistered(connection);
    }

    /// <summary>
    /// Test UseSqliteNoCaseReplacement on a SqliteConnection keeps the collation and functions after the connection is closed and opened again.
    /// </summary>
    /// <remarks>Microsoft.Data.Sqlite keeps the registrations on the connection object and applies them each time it's opened.</remarks>
    [TestMethod]
    public void UseSqliteNoCaseReplacement_ConnectionReopened_KeepsReplacements()
    {
        // ARRANGE
        using SqliteConnection connection = new(DatabaseUtils.GetSqliteConnectionString(Path.Combine(this._testContext.TestTempDirectory!, "NoCase.db")));
        connection.UseSqliteNoCaseReplacement();
        connection.Open();
        AssertNoCaseReplacementsRegistered(connection);

        // ACT
        connection.Close();
        connection.Open();

        // ASSERT
        AssertNoCaseReplacementsRegistered(connection);
    }

    /// <summary>
    /// Test UseSqliteNoCaseReplacement with a connection that was opened before it was given to EF Core.
    /// </summary>
    /// <param name="inMemory">Whether the database is in memory (the usual reason for opening the connection first) or a file.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>EF Core doesn't raise ConnectionOpened for a connection it didn't open itself.</remarks>
    [TestMethod]
    [DataRow(true, DisplayName = "ConnectionOpenedBeforeEfCore In memory")]
    [DataRow(false, DisplayName = "ConnectionOpenedBeforeEfCore File")]
    public async Task UseSqliteNoCaseReplacement_ConnectionOpenedBeforeEfCore_RegistersReplacements(bool inMemory)
    {
        // ARRANGE
        string dataSource = inMemory ? ":memory:" : Path.Combine(this._testContext.TestTempDirectory!, "OpenConnection.db");

        using SqliteConnection connection = new(DatabaseUtils.GetSqliteConnectionString(dataSource));
        await connection.OpenAsync(this._testContext.CancellationToken).ConfigureAwait(false);

        DbContextOptionsBuilder optionsBuilder = new DbContextOptionsBuilder().UseSqlite(connection);
        optionsBuilder.UseSqliteNoCaseReplacement();

        using DbContext context = new(optionsBuilder.Options);

        // ACT / ASSERT
        await this.AssertNoCaseReplacementsRegisteredAsync(context.Database).ConfigureAwait(false);
    }

    /// <summary>
    /// Test UseSqliteNoCaseReplacement with an open connection set with SetDbConnection, through a query EF Core translates to a nocase_* function.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task UseSqliteNoCaseReplacement_OpenConnectionFromSetDbConnection_RegistersReplacements()
    {
        // ARRANGE
        using SqliteConnection connection = new(DatabaseUtils.GetSqliteConnectionString(":memory:"));
        await connection.OpenAsync(this._testContext.CancellationToken).ConfigureAwait(false);

        using Context context = new(
            DatabaseTypes.Sqlite,
            DatabaseUtils.GetConnectionString(this._testContext, DatabaseTypes.Sqlite),
            customConfigurationActions: optionsBuilder => optionsBuilder.UseSqliteNoCaseReplacement());

        context.Database.SetDbConnection(connection);
        await context.Database.EnsureCreatedAsync(this._testContext.CancellationToken).ConfigureAwait(false);
        await DatabaseUtils.CreateTestTableEntriesAsync(context, "École", 1, this._testContext.CancellationToken).ConfigureAwait(false);

        // ACT
        int count = await context.TestTable1
            .CountAsync(e => EF.Functions.Collate(e.TestField, SqliteUnicodeFunctionNames.NoCaseCollation).Contains("éc"), this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, count, "Invalid count");
    }

    /// <summary>
    /// Test UseSqliteNoCaseReplacement with context pooling, on the first and second lease of the same context.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task UseSqliteNoCaseReplacement_ContextPooling_RegistersReplacementsOnEachLease()
    {
        // ARRANGE
        DbContextOptionsBuilder<PooledContext> optionsBuilder = new();
        optionsBuilder.UseSqlite(DatabaseUtils.GetConnectionString(this._testContext, DatabaseTypes.Sqlite));
        optionsBuilder.UseSqliteNoCaseReplacement();

        PooledDbContextFactory<PooledContext> factory = new(optionsBuilder.Options, poolSize: 1);

        PooledContext firstLease;

        await using (PooledContext context = await factory.CreateDbContextAsync(this._testContext.CancellationToken).ConfigureAwait(false))
        {
            firstLease = context;
            await this.AssertNoCaseReplacementsRegisteredAsync(context.Database).ConfigureAwait(false);
        }

        // ACT
        await using PooledContext secondLease = await factory.CreateDbContextAsync(this._testContext.CancellationToken).ConfigureAwait(false);

        // ASSERT
        Assert.AreSame(firstLease, secondLease, "The context has not been reused from the pool");
        await this.AssertNoCaseReplacementsRegisteredAsync(secondLease.Database).ConfigureAwait(false);
    }

    /// <summary>
    /// Test UseSqliteNoCaseReplacement with a connection that wraps a SqliteConnection but isn't one (as a profiling or tracing wrapper would).
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>The collation and functions can only be registered on a SqliteConnection, so the first command fails rather than NOCASE silently staying ASCII only.</remarks>
    [TestMethod]
    public async Task UseSqliteNoCaseReplacement_WrappedConnection_ThrowsInvalidOperationException()
    {
        // ARRANGE
        using WrappedSqliteConnection connection = new(DatabaseUtils.GetSqliteConnectionString(":memory:"));

        DbContextOptionsBuilder optionsBuilder = new DbContextOptionsBuilder().UseSqlite(connection);
        optionsBuilder.UseSqliteNoCaseReplacement();

        using DbContext context = new(optionsBuilder.Options);

        // ACT / ASSERT
        InvalidOperationException ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => context.Database.ExecuteScalarAsync<int>("SELECT 1", this._testContext.CancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.AreEqual(
            $"UseSqliteNoCaseReplacement needs a SqliteConnection, but the command's connection is a {nameof(WrappedSqliteConnection)}.",
            ex.Message,
            "Invalid exception message");
    }

    #endregion UseSqliteNoCaseReplacement tests

    #region private methods

    /// <summary>
    /// Asserts that the NOCASE collation, the upper function and the nocase_* functions have been replaced or registered on an open connection.
    /// </summary>
    /// <param name="connection">The open connection.</param>
    private static void AssertNoCaseReplacementsRegistered(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = "SELECT 'é' = 'É' COLLATE NOCASE";
        long noCaseEquals = (long)command.ExecuteScalar()!;

        command.CommandText = "SELECT upper('é')";
        string? upper = (string?)command.ExecuteScalar();

        command.CommandText = "SELECT nocase_instr('ÉCOLE', 'é')";
        long position = (long)command.ExecuteScalar()!;

        Assert.AreEqual(1L, noCaseEquals, "The NOCASE collation has not been replaced");
        Assert.AreEqual("É", upper, "The upper function has not been replaced");
        Assert.AreEqual(1L, position, "The nocase_* functions have not been registered");
    }

    /// <summary>
    /// Asserts that the NOCASE collation, the upper function and the nocase_* functions have been replaced or registered on a context's connection.
    /// </summary>
    /// <param name="database">The context's database.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    private async Task AssertNoCaseReplacementsRegisteredAsync(DatabaseFacade database)
    {
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        bool noCaseEquals = await database.ExecuteScalarAsync<bool>("SELECT 'é' = 'É' COLLATE NOCASE", cancellationToken).ConfigureAwait(false);
        string? upper = await database.ExecuteScalarAsync<string>("SELECT upper('é')", cancellationToken).ConfigureAwait(false);
        int position = await database.ExecuteScalarAsync<int>("SELECT nocase_instr('ÉCOLE', 'é')", cancellationToken).ConfigureAwait(false);

        Assert.IsTrue(noCaseEquals, "The NOCASE collation has not been replaced");
        Assert.AreEqual("É", upper, "The upper function has not been replaced");
        Assert.AreEqual(1, position, "The nocase_* functions have not been registered");
    }

    #endregion private methods
}