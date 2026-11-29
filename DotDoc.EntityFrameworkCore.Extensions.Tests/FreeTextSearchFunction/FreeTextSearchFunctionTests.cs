// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Data;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model.FreeTextSearch;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.FreeTextSearchFunction;

/// <summary>
/// Tests for the FreeTextSearchFunction extension.
/// </summary>
[TestClass]
public class FreeTextSearchFunctionTests
{
    #region private fields

    /// <summary>
    /// The MSTest <see cref="TestContext"/> for the current test.
    /// </summary>
    private readonly TestContext _testContext;

    #endregion private fields

    #region public constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="FreeTextSearchFunctionTests"/> class.
    /// </summary>
    /// <param name="testContext">The MSTest test context.</param>
    public FreeTextSearchFunctionTests(TestContext testContext)
    {
        this._testContext = testContext;
    }

    #endregion public constructors

    #region UseFreeTextSearchExtensions tests

    /// <summary>
    /// Test UseFreeTextSearchExtensions with a Null DbContextOptionsBuilder OptionsBuilder parameter.
    /// </summary>
    [TestMethod]
    public void UseFreeTextSearchExtensions_NullOptionsBuilder_ThrowsArgumentNullException()
    {
        // ARRANGE
        DbContextOptionsBuilder optionsBuilder = null!;

        // ACT / ASSERT
        Assert.ThrowsExactly<ArgumentNullException>(() => optionsBuilder.UseFreeTextSearchExtensions(), "Unexpected exception");
    }

    #endregion UseFreeTextSearchExtensions tests

    #region SetStemmingTable tests

    /// <summary>
    /// Test SetStemmingTable with a Null EntityTypeBuilder EntityBuilder parameter.
    /// </summary>
    [TestMethod]
    public void SetStemmingTable_NullEntityBuilder_ThrowsArgumentNullException()
    {
        // ARRANGE
        EntityTypeBuilder<FreeText>? entityBuilder = null;
        string tableName = "dummy";

        // ACT / ASSERT
        ArgumentNullException e = Assert.ThrowsExactly<ArgumentNullException>(() => entityBuilder!.SetStemmingTable(tableName), "Unexpected exception");
        Assert.AreEqual(nameof(entityBuilder), e.ParamName, "Invalid parameter name");
    }

    /// <summary>
    /// Test SetStemmingTable with a Null or Empty String TableName parameter.
    /// </summary>
    /// <param name="tableName">The stemming table name.</param>
    /// <param name="exceptionType">The type of exception raised.</param>
    /// <remarks>The exception is thrown when the model is built, so no database is needed.</remarks>
    [TestMethod]
    [DataRow(null, typeof(ArgumentNullException), DisplayName = "NullOrEmptyTableName Null")]
    [DataRow("", typeof(ArgumentException), DisplayName = "NullOrEmptyTableName Empty")]
    public void SetStemmingTable_NullOrEmptyTableName_ThrowsArgumentException(string tableName, Type exceptionType)
    {
        // ARRANGE
        using Context context = new(
            DatabaseTypes.Sqlite,
            DatabaseUtils.GetDummyConnectionString(DatabaseTypes.Sqlite),
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.SharedTypeEntity<FreeText>(Context.TestFreeTextTableName)
                    .SetStemmingTable(tableName);
            });

        // ACT / ASSERT
        Exception e = Assert.Throws<Exception>(() => context.Model, "Unexpected exception");

        Assert.AreEqual(exceptionType, e.GetType(), "Invalid exception type");
    }

    #endregion SetStemmingTable tests

    #region GetStemmingTable tests

    /// <summary>
    /// Test GetStemmingTable with a Null IEntityType EntityType parameter.
    /// </summary>
    [TestMethod]
    public void GetStemmingTable_NullEntityType_ThrowsArgumentNullException()
    {
        // ARRANGE
        IEntityType? entityType = null;

        // ACT / ASSERT
        Assert.ThrowsExactly<ArgumentNullException>(() => entityType!.GetStemmingTable(), "Unexpected exception");
    }

    /// <summary>
    /// Test SetStemmingTable and GetStemmingTable.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task GetStemmingTable_StemmingTableSet_ReturnsTableName()
    {
        // ARRANGE / ACT (SetStemmingTable is called in Context.OnModelCreating).
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, DatabaseTypes.Sqlite).ConfigureAwait(false);

        IEntityType entityType = context.Model.FindEntityType(Context.TestFreeTextTableName)!;
        string? stemmingTableName = entityType.GetStemmingTable();

        // ASSERT
        Assert.AreEqual(Context.TestFreeTextStemmingTableName, stemmingTableName, "Invalid stemming table name");
    }

    #endregion GetStemmingTable tests

    #region FreeTextSearch tests

    /// <summary>
    /// Test FreeTextSearch where a stemming table name has not been specified.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task FreeTextSearch_SqliteNoStemmingTable_ThrowsInvalidOperationException()
    {
        // ARRANGE
        // Create a new freetext table with no stemming table specified.
        string tableName = $"{Context.TestFreeTextTableName}2";

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType: DatabaseTypes.Sqlite,
            useFreeTextSearch: true,
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.SharedTypeEntity<FreeText>(tableName)
                    .Property<long>(nameof(FreeText.Id))
                    .HasColumnName("ROWID");
            })
            .ConfigureAwait(false);

        string searchValue = "Apple";

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            async () =>
            {
                await context.Set<FreeText>(tableName)
                    .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, searchValue, true))
                    .ToListAsync(this._testContext.CancellationToken)
                    .ConfigureAwait(false);
            },
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.Contains("Stemming table not specified", exception.Message, "Unexpected exception message");
    }

    /// <summary>
    /// Test FreeTextSearch where the stemming table does not exist.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task FreeTextSearch_SqliteStemmingTableMissing_ThrowsSqliteException()
    {
        // ARRANGE
        // Assign a non existent stemming table name to the free text table.
        string stemmingTableName = "NonExistentTableName";

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType: DatabaseTypes.Sqlite,
            useFreeTextSearch: true,
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.SharedTypeEntity<FreeText>(Context.TestFreeTextTableName)
                    .SetStemmingTable(stemmingTableName)
                    .Property<long>(nameof(FreeText.Id))
                    .HasColumnName("ROWID");
            })
            .ConfigureAwait(false);

        string searchValue = "Apple";

        // ACT / ASSERT
        // The stemming table doesn't need to be in the model, so it's SQLite that finds it doesn't exist.
        SqliteException exception = await Assert.ThrowsExactlyAsync<SqliteException>(
            async () =>
            {
                await context.TestFreeText
                    .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, searchValue, true))
                    .ToListAsync(this._testContext.CancellationToken)
                    .ConfigureAwait(false);
            },
            "Unexpected exception");

        Assert.Contains(stemmingTableName, exception.Message, "Unexpected exception message");
    }

    /// <summary>
    /// Test FreeTextSearch.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"FreeText {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"FreeText {DatabaseTypes.SqlServer}")]
    public async Task FreeTextSearch_FreeText_ReturnsMatchingRows(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, databaseType, useFreeTextSearch: true).ConfigureAwait(false);

        int count = 1;
        string value = "Apple";
        string searchValue = "Apple";

        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, value, this._testContext.CancellationToken).ConfigureAwait(false);

        // ACT
        List<FreeText> rows = await context.TestFreeText
            .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, searchValue))
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.HasCount(count, rows, "Invalid count");
        Assert.AreEqual(value, rows[0].FreeTextField, "Unexpected field value");
    }

    /// <summary>
    /// Test FreeTextSearch with bool useStemming parameter.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="useStemming">A value indicating whether stemming will be used when searching.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"UseStemming {DatabaseTypes.Sqlite} stemming on")]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"UseStemming {DatabaseTypes.Sqlite} stemming off")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"UseStemming {DatabaseTypes.SqlServer} stemming on")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"UseStemming {DatabaseTypes.SqlServer} stemming off")]
    public async Task FreeTextSearch_UseStemming_ReturnsMatchingRows(string databaseType, bool useStemming)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, databaseType, useFreeTextSearch: true).ConfigureAwait(false);

        int count = useStemming ? 1 : 0;
        string value = "Apple";
        string searchValue = "Apples";

        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, value, this._testContext.CancellationToken).ConfigureAwait(false);

        // ACT
        List<FreeText> rows = await context.TestFreeText
            .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, searchValue, useStemming))
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.HasCount(count, rows, "Invalid count");

        if (rows.Count > 0)
        {
            Assert.AreEqual(value, rows[0].FreeTextField, "Unexpected field value");
        }
    }

    /// <summary>
    /// Test FreeTextSearch with int LanguageTerm parameter.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"LanguageTerm {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"LanguageTerm {DatabaseTypes.SqlServer}")]
    public async Task FreeTextSearch_LanguageTerm_ReturnsMatchingRows(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, databaseType, useFreeTextSearch: true).ConfigureAwait(false);

        int count = 1;
        string value = "Apple";
        string searchValue = "Apple";

        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, value, this._testContext.CancellationToken).ConfigureAwait(false);

        // ACT
        List<FreeText> rows = await context.TestFreeText
            .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, searchValue, Context.EnglishLanguageTerm))
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.HasCount(count, rows, "Invalid count");
        Assert.AreEqual(value, rows[0].FreeTextField, "Unexpected field value");
    }

    /// <summary>
    /// Test FreeTextSearch with bool useStemming and int LanguageTerm parameters.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="useStemming">A value indicating whether stemming will be used when searching.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"UseStemmingAndLanguageTerm {DatabaseTypes.Sqlite} stemming on")]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"UseStemmingAndLanguageTerm {DatabaseTypes.Sqlite} stemming off")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"UseStemmingAndLanguageTerm {DatabaseTypes.SqlServer} stemming on")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"UseStemmingAndLanguageTerm {DatabaseTypes.SqlServer} stemming off")]
    public async Task FreeTextSearch_UseStemmingAndLanguageTerm_ReturnsMatchingRows(string databaseType, bool useStemming)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, databaseType, useFreeTextSearch: true).ConfigureAwait(false);

        int count = useStemming ? 1 : 0;
        string value = "Apple";
        string searchValue = "Apples";

        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, value, this._testContext.CancellationToken).ConfigureAwait(false);

        // ACT
        List<FreeText> rows = await context.TestFreeText
            .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, searchValue, useStemming, Context.EnglishLanguageTerm))
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.HasCount(count, rows, "Invalid count");

        if (rows.Count > 0)
        {
            Assert.AreEqual(value, rows[0].FreeTextField, "Unexpected field value");
        }
    }

    /// <summary>
    /// Test FreeTextSearch called outside of a query.
    /// </summary>
    /// <param name="overload">The FreeTextSearch overload to call (1-4).</param>
    /// <remarks>The function can only be translated to SQL, so calling it directly (or after the query has switched to client evaluation) must throw.</remarks>
    [TestMethod]
    [DataRow(1, DisplayName = "OutsideQuery FreeTextSearch(propertyReference, freeText)")]
    [DataRow(2, DisplayName = "OutsideQuery FreeTextSearch(propertyReference, freeText, useStemming)")]
    [DataRow(3, DisplayName = "OutsideQuery FreeTextSearch(propertyReference, freeText, languageTerm)")]
    [DataRow(4, DisplayName = "OutsideQuery FreeTextSearch(propertyReference, freeText, useStemming, languageTerm)")]
    public void FreeTextSearch_OutsideQuery_ThrowsInvalidOperationException(int overload)
    {
        // ARRANGE
        DbFunctions dbFunctions = EF.Functions;
        string propertyReference = "Apple";
        string freeText = "Apple";

        Action freeTextSearch = overload switch
        {
            1 => () => dbFunctions.FreeTextSearch(propertyReference, freeText),
            2 => () => dbFunctions.FreeTextSearch(propertyReference, freeText, true),
            3 => () => dbFunctions.FreeTextSearch(propertyReference, freeText, Context.EnglishLanguageTerm),
            4 => () => dbFunctions.FreeTextSearch(propertyReference, freeText, true, Context.EnglishLanguageTerm),
            _ => throw new ArgumentOutOfRangeException(nameof(overload))
        };

        // ACT / ASSERT
        Assert.ThrowsExactly<InvalidOperationException>(freeTextSearch, "Unexpected exception");
    }

    /// <summary>
    /// Test FreeTextSearch generates the correct SQL Server function.
    /// </summary>
    /// <param name="expectedFunction">The expected SQL Server function (FREETEXT when stemming, otherwise CONTAINS).</param>
    /// <param name="useStemming">The useStemming parameter value, or <see langword="null"/> to use an overload without it.</param>
    /// <param name="languageTerm">The languageTerm parameter value, or <see langword="null"/> to use an overload without it.</param>
    /// <remarks>The SQL is generated without being run, so this test does not need a SQL Server.</remarks>
    [TestMethod]
    [DataRow("CONTAINS", null, null, DisplayName = "SqlServerOverloads FreeTextSearch(propertyReference, freeText)")]
    [DataRow("FREETEXT", true, null, DisplayName = "SqlServerOverloads FreeTextSearch(propertyReference, freeText, true)")]
    [DataRow("CONTAINS", false, null, DisplayName = "SqlServerOverloads FreeTextSearch(propertyReference, freeText, false)")]
    [DataRow("CONTAINS", null, 1033, DisplayName = "SqlServerOverloads FreeTextSearch(propertyReference, freeText, 1033)")]
    [DataRow("FREETEXT", true, 1033, DisplayName = "SqlServerOverloads FreeTextSearch(propertyReference, freeText, true, 1033)")]
    [DataRow("CONTAINS", false, 1033, DisplayName = "SqlServerOverloads FreeTextSearch(propertyReference, freeText, false, 1033)")]
    public void FreeTextSearch_SqlServerOverloads_UseContainsOrFreeText(string expectedFunction, bool? useStemming, int? languageTerm)
    {
        // ARRANGE
        using Context context = new(DatabaseTypes.SqlServer, "Server=localhost;Initial Catalog=Dummy", useFreeTextSearch: true);

        string searchValue = "Apple";

        IQueryable<FreeText> query = (useStemming, languageTerm) switch
        {
            (null, null) => context.TestFreeText.Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, searchValue)),
            ({ } stemming, null) => context.TestFreeText.Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, searchValue, stemming)),
            (null, { } language) => context.TestFreeText.Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, searchValue, language)),
            ({ } stemming, { } language) => context.TestFreeText.Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, searchValue, stemming, language))
        };

        // ACT
        string sql = query.ToQueryString();

        // ASSERT
        Assert.Contains($"{expectedFunction}(", sql, "Invalid SQL Server function.");

        if (languageTerm is null)
        {
            Assert.DoesNotContain("LANGUAGE", sql, "Unexpected LANGUAGE term.");
        }
        else
        {
            Assert.Contains($"LANGUAGE {languageTerm}", sql, "Missing LANGUAGE term.");
        }
    }

    /// <summary>
    /// Test FreeTextSearch on SQLite only uses the first useStemming value for each table in a query.
    /// </summary>
    /// <param name="firstUseStemming">The useStemming value of the first FreeTextSearch call.</param>
    /// <param name="secondUseStemming">The useStemming value of the second FreeTextSearch call.</param>
    /// <param name="expectedCount">The expected number of rows.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// SQLite uses a separate table for stemming. Both calls search the same table in the query, which uses the table chosen by the first
    /// call (a documented limitation). "Apples" only matches "Apple" in the stemming table.
    /// </remarks>
    [TestMethod]
    [DataRow(true, false, 1, DisplayName = "SqliteSecondUseStemming Stemming on then off")]
    [DataRow(false, true, 0, DisplayName = "SqliteSecondUseStemming Stemming off then on")]
    public async Task FreeTextSearch_SqliteSecondUseStemming_IsIgnored(bool firstUseStemming, bool secondUseStemming, int expectedCount)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, DatabaseTypes.Sqlite, useFreeTextSearch: true).ConfigureAwait(false);

        string value = "Apple";

        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, value, this._testContext.CancellationToken).ConfigureAwait(false);

        // ACT
        List<FreeText> rows = await context.TestFreeText
            .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "Apples", firstUseStemming))
            .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "Apple", secondUseStemming))
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.HasCount(expectedCount, rows, "Invalid count");
    }

    /// <summary>
    /// Test FreeTextSearch and EF Core's own method translations work together.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="connectionString">A connection string for the database type (no connection is opened).</param>
    /// <param name="expectedContainsSql">The SQL EF Core generates for <see cref="string.Contains(string)"/> on the database type.</param>
    /// <remarks>
    /// The test <see cref="Context"/> calls <see cref="FreeTextSearchExtensions.UseFreeTextSearchExtensions"/>. Its translator must be added to
    /// EF Core's translators rather than replacing them, otherwise methods such as Substring and Math.Abs can't be translated.
    /// The SQL is generated without being run, so this test does not need a database.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, "Data Source=:memory:", "INSTR(", DisplayName = $"WithOtherTranslations {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, "Server=localhost;Initial Catalog=Dummy", "LIKE", DisplayName = $"WithOtherTranslations {DatabaseTypes.SqlServer}")]
    public void FreeTextSearch_WithOtherTranslations_TranslatesAll(string databaseType, string connectionString, string expectedContainsSql)
    {
        // ARRANGE
        using Context context = new(databaseType, connectionString, useFreeTextSearch: true);

        // ACT
        string containsSql = context.TestTable1.Where(e => e.TestField.Contains("Test")).ToQueryString();
        string substringSql = context.TestTable1.Where(e => e.TestField.Substring(0, 2) == "Te").ToQueryString();
        string absSql = context.TestTable1.Where(e => Math.Abs(e.Id) > 1).ToQueryString();
        string freeTextSearchSql = context.TestFreeText.Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "Apple")).ToQueryString();

        // ASSERT
        Assert.Contains(expectedContainsSql, containsSql.ToUpperInvariant(), "Contains not translated.");
        Assert.Contains("SUBSTR", substringSql.ToUpperInvariant(), "Substring not translated.");
        Assert.Contains("ABS(", absSql.ToUpperInvariant(), "Math.Abs not translated.");
        Assert.Contains(databaseType == DatabaseTypes.Sqlite ? "MATCH(" : "CONTAINS(", freeTextSearchSql.ToUpperInvariant(), "FreeTextSearch not translated.");
    }

    /// <summary>
    /// Test FreeTextSearch with stemming on SQLite, in a query that also uses another shared-type entity type without a stemming table.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Only the free text table is swapped for its stemming table; the property bag entity type is left alone.
    /// "Apples" only matches "Apple" in the stemming table, so one row shows the free text table was swapped.
    /// </remarks>
    [TestMethod]
    public async Task FreeTextSearch_SqliteStemmingWithOtherSharedType_LeavesOtherTypeAlone()
    {
        // ARRANGE
        const string propertyBagTableName = "PropertyBag";
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType: DatabaseTypes.Sqlite,
            useFreeTextSearch: true,
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.SharedTypeEntity<Dictionary<string, object>>(propertyBagTableName, builder =>
                {
                    builder.Property<long>("Id");
                    builder.Property<string>("Name");
                    builder.HasKey("Id");
                });
            })
            .ConfigureAwait(false);

        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, "Apple", cancellationToken).ConfigureAwait(false);
        await context.Database.ExecuteSqlRawAsync($"INSERT INTO {propertyBagTableName} (Id, Name) VALUES (1, 'Bag')", cancellationToken).ConfigureAwait(false);

        // ACT
        List<FreeText> rows = await (
            from freeText in context.TestFreeText
            from propertyBag in context.Set<Dictionary<string, object>>(propertyBagTableName)
            where EF.Functions.FreeTextSearch(freeText.FreeTextField!, "Apples", true) && EF.Property<string>(propertyBag, "Name") == "Bag"
            select freeText)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.HasCount(1, rows, "Invalid count");
    }

    /// <summary>
    /// Test FreeTextSearch on SQLite where the same table is used twice in a query, each with its own useStemming value.
    /// </summary>
    /// <param name="appleUseStemming">The useStemming value of the search on the first use of the table.</param>
    /// <param name="bananaUseStemming">The useStemming value of the search on the second use of the table.</param>
    /// <param name="expectedCount">The expected number of rows.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Each use of a table in a query is replaced with its stemming table or not, depending on its own first search. "Apples" and "Bananas"
    /// only match "Apple" and "Banana" with stemming, so a row is only found when both searches use stemming.
    /// </remarks>
    [TestMethod]
    [DataRow(true, true, 1, DisplayName = "SqliteSameTableUsedTwice Stemming on and on")]
    [DataRow(true, false, 0, DisplayName = "SqliteSameTableUsedTwice Stemming on and off")]
    [DataRow(false, true, 0, DisplayName = "SqliteSameTableUsedTwice Stemming off and on")]
    [DataRow(false, false, 0, DisplayName = "SqliteSameTableUsedTwice Stemming off and off")]
    public async Task FreeTextSearch_SqliteSameTableUsedTwice_UsesEachUseStemming(bool appleUseStemming, bool bananaUseStemming, int expectedCount)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, DatabaseTypes.Sqlite, useFreeTextSearch: true).ConfigureAwait(false);

        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, "Apple", cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();
        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, "Banana", cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT
        List<string?[]> rows = await (
            from apple in context.TestFreeText
            from banana in context.TestFreeText
            where EF.Functions.FreeTextSearch(apple.FreeTextField!, "Apples", appleUseStemming)
                && EF.Functions.FreeTextSearch(banana.FreeTextField!, "Bananas", bananaUseStemming)
            select new[] { apple.FreeTextField, banana.FreeTextField })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.HasCount(expectedCount, rows, "Invalid count");

        if (rows.Count > 0)
        {
            Assert.AreEqual("Apple", rows[0][0], "Unexpected first field value");
            Assert.AreEqual("Banana", rows[0][1], "Unexpected second field value");
        }
    }

    /// <summary>
    /// Test FreeTextSearch on SQLite with a search without stemming, and a search with stemming of the same table in a subquery.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Only the subquery's table is replaced with its stemming table. "pie" matches "Apple pie" without stemming, and "Apples" only matches
    /// "Apple pie" with stemming, so the row is only found if each search uses its own useStemming value. The rows are matched by Id,
    /// which is mapped to ROWID, so it's the same in both tables.
    /// </remarks>
    [TestMethod]
    public async Task FreeTextSearch_SqliteStemmingInSubquery_UsesEachUseStemming()
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, DatabaseTypes.Sqlite, useFreeTextSearch: true).ConfigureAwait(false);

        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, "Apple", cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();
        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, "Apple pie", cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();
        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, "Banana", cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT
        List<FreeText> rows = await context.TestFreeText
            .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "pie", false)
                && context.TestFreeText.Any(s => s.Id == e.Id && EF.Functions.FreeTextSearch(s.FreeTextField!, "Apples", true)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.HasCount(1, rows, "Invalid count");
        Assert.AreEqual("Apple pie", rows[0].FreeTextField, "Unexpected field value");
    }

    /// <summary>
    /// Test FreeTextSearch on SQLite with a union of a search with stemming and a search without stemming.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Each half of the union uses its own table. "Apples" matches "Apple" with stemming, and "Bananas" only matches "Banana" with stemming,
    /// so only "Apple" is found if each search uses its own useStemming value.
    /// </remarks>
    [TestMethod]
    public async Task FreeTextSearch_SqliteStemmingInUnion_UsesEachUseStemming()
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, DatabaseTypes.Sqlite, useFreeTextSearch: true).ConfigureAwait(false);

        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, "Apple", cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();
        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, "Banana", cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT
        List<string?> rows = await context.TestFreeText
            .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "Apples", true))
            .Select(e => e.FreeTextField)
            .Union(context.TestFreeText
                .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "Bananas", false))
                .Select(e => e.FreeTextField))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.HasCount(1, rows, "Invalid count");
        Assert.AreEqual("Apple", rows[0], "Unexpected field value");
    }

    /// <summary>
    /// Test FreeTextSearch with stemming on SQLite of a table with no stemming table, in a query that also uses a table with one.
    /// </summary>
    /// <remarks>
    /// Whether a search can use stemming depends only on the table being searched, not on the other tables in the query.
    /// The SQL is generated without being run, so this test does not need a database.
    /// </remarks>
    [TestMethod]
    public void FreeTextSearch_SqliteTableWithoutStemmingTable_ThrowsInvalidOperationException()
    {
        // ARRANGE
        string tableName = $"{Context.TestFreeTextTableName}2";

        using Context context = new(
            DatabaseTypes.Sqlite,
            DatabaseUtils.GetDummyConnectionString(DatabaseTypes.Sqlite),
            useFreeTextSearch: true,
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.SharedTypeEntity<FreeText>(tableName)
                    .Property<long>(nameof(FreeText.Id))
                    .HasColumnName("ROWID");
            });

        IQueryable<FreeText> query =
            from freeText in context.TestFreeText
            from noStemming in context.Set<FreeText>(tableName)
            where EF.Functions.FreeTextSearch(noStemming.FreeTextField!, "Apples", true)
            select freeText;

        // ACT / ASSERT
        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(() => query.ToQueryString(), "Unexpected exception");

        Assert.Contains("Stemming table not specified", exception.Message, "Unexpected exception message");
    }

    /// <summary>
    /// Test FreeTextSearch with stemming on SQLite where the stemming table isn't in the model.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The stemming table only needs to exist in the database, with the same columns as the table being searched.
    /// "Apples" only matches "Apple" with stemming.
    /// </remarks>
    [TestMethod]
    public async Task FreeTextSearch_SqliteStemmingTableNotInModel_ReturnsMatchingRows()
    {
        // ARRANGE
        string stemmingTableName = $"{Context.TestFreeTextStemmingTableName}2";
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType: DatabaseTypes.Sqlite,
            useFreeTextSearch: true,
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.SharedTypeEntity<FreeText>(Context.TestFreeTextTableName)
                    .SetStemmingTable(stemmingTableName);
            })
            .ConfigureAwait(false);

        string sql =
@$"
CREATE VIRTUAL TABLE {stemmingTableName} USING FTS5 (
    {nameof(FreeText.FreeTextField)},
    tokenize = 'porter unicode61 remove_diacritics 2'
);

INSERT INTO {stemmingTableName} ({nameof(FreeText.FreeTextField)}) VALUES ('Apple');";

        await context.Database.ExecuteSqlRawAsync(sql, cancellationToken).ConfigureAwait(false);
        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, "Apple", cancellationToken).ConfigureAwait(false);

        IQueryable<FreeText> query = context.TestFreeText.Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "Apples", true));

        // ACT
        string querySql = query.ToQueryString();
        List<FreeText> rows = await query.ToListAsync(cancellationToken).ConfigureAwait(false);

        // ASSERT
        Assert.IsNull(context.Model.FindEntityType(stemmingTableName), "Stemming table is in the model");
        Assert.Contains(@$"""{stemmingTableName}"" AS", querySql, "Stemming table not searched");
        Assert.HasCount(1, rows, "Invalid count");
        Assert.AreEqual("Apple", rows[0].FreeTextField, "Unexpected field value");
    }

    /// <summary>
    /// Test FreeTextSearch on SQLite of a table mapped as an ordinary entity type, not a shared type entity.
    /// </summary>
    /// <param name="useStemming">A value indicating whether stemming will be used when searching.</param>
    /// <param name="expectedCount">The expected number of rows.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The stemming table isn't in the model, so nothing else uses the class and it doesn't need to be a shared type entity.
    /// The table is excluded from migrations so that EnsureCreated doesn't create it; the test creates both FTS tables itself.
    /// "Apples" only matches "Apple" with stemming.
    /// </remarks>
    [TestMethod]
    [DataRow(true, 1, DisplayName = "SqliteOrdinaryEntityType Stemming on")]
    [DataRow(false, 0, DisplayName = "SqliteOrdinaryEntityType Stemming off")]
    public async Task FreeTextSearch_SqliteOrdinaryEntityType_ReturnsMatchingRows(bool useStemming, int expectedCount)
    {
        // ARRANGE
        const string tableName = nameof(UnsharedFreeText);
        const string stemmingTableName = $"{tableName}_Stemming";
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType: DatabaseTypes.Sqlite,
            useFreeTextSearch: true,
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.Entity<UnsharedFreeText>()
                    .ToTable(tableName, table => table.ExcludeFromMigrations())
                    .SetStemmingTable(stemmingTableName)
                    .Property(e => e.Id)
                    .HasColumnName("ROWID");
            })
            .ConfigureAwait(false);

        string sql =
@$"
CREATE VIRTUAL TABLE {tableName} USING FTS5 (
    {nameof(UnsharedFreeText.FreeTextField)},
    tokenize = 'unicode61 remove_diacritics 2'
);

CREATE VIRTUAL TABLE {stemmingTableName} USING FTS5 (
    {nameof(UnsharedFreeText.FreeTextField)},
    tokenize = 'porter unicode61 remove_diacritics 2'
);

INSERT INTO {stemmingTableName} ({nameof(UnsharedFreeText.FreeTextField)}) VALUES ('Apple');";

        await context.Database.ExecuteSqlRawAsync(sql, cancellationToken).ConfigureAwait(false);

        context.Add(new UnsharedFreeText { FreeTextField = "Apple" });
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT
        List<UnsharedFreeText> rows = await context.Set<UnsharedFreeText>()
            .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "Apples", useStemming))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.IsFalse(context.Model.FindEntityType(typeof(UnsharedFreeText))!.HasSharedClrType, "Entity type is a shared type entity");
        Assert.HasCount(expectedCount, rows, "Invalid count");

        if (rows.Count > 0)
        {
            Assert.AreEqual("Apple", rows[0].FreeTextField, "Unexpected field value");
        }
    }

    /// <summary>
    /// Test EF Core's ExecuteDelete / ExecuteUpdate on SQLite with a FreeTextSearch with stemming in the Where clause.
    /// </summary>
    /// <param name="methodName">The name of the EF Core method to test.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The table being searched is replaced with its stemming table, so the stemming table is the one deleted from or updated, and the table being
    /// searched is left alone. "Apples" only matches "Apple" with stemming.
    /// </remarks>
    [TestMethod]
    [DataRow(nameof(EntityFrameworkQueryableExtensions.ExecuteDeleteAsync), DisplayName = $"SqliteExecuteDeleteOrUpdate {nameof(EntityFrameworkQueryableExtensions.ExecuteDeleteAsync)}")]
    [DataRow(nameof(EntityFrameworkQueryableExtensions.ExecuteUpdateAsync), DisplayName = $"SqliteExecuteDeleteOrUpdate {nameof(EntityFrameworkQueryableExtensions.ExecuteUpdateAsync)}")]
    public async Task FreeTextSearch_SqliteExecuteDeleteOrUpdate_ChangesStemmingTable(string methodName)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, DatabaseTypes.Sqlite, useFreeTextSearch: true).ConfigureAwait(false);

        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, "Apple", cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();
        await DatabaseUtils.CreateTestFreeTextTableEntryAsync(context, "Banana", cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        IQueryable<FreeText> source = context.TestFreeText.Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "Apples", true));

        // ACT
        int count = methodName switch
        {
            nameof(EntityFrameworkQueryableExtensions.ExecuteDeleteAsync) => await source
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false),

            nameof(EntityFrameworkQueryableExtensions.ExecuteUpdateAsync) => await source
                .ExecuteUpdateAsync(builder => builder.SetProperty(e => e.FreeTextField, "Cherry"), cancellationToken)
                .ConfigureAwait(false),

            _ => throw new ArgumentException($"Unknown method {methodName}", nameof(methodName))
        };

        // ASSERT
        Assert.AreEqual(1, count, "Invalid count");

        List<string?> rows = await context.TestFreeText
            .OrderBy(e => e.Id)
            .Select(e => e.FreeTextField)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<string?> stemmingRows = await context.TestFreeTextStemming
            .OrderBy(e => e.Id)
            .Select(e => e.FreeTextField)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        string[] expectedRows = ["Apple", "Banana"];
        string[] expectedStemmingRows = methodName == nameof(EntityFrameworkQueryableExtensions.ExecuteDeleteAsync)
            ? ["Banana"]
            : ["Cherry", "Banana"];

        Assert.AreSequenceEqual(expectedRows, rows, "The table being searched has been changed");
        Assert.AreSequenceEqual(expectedStemmingRows, stemmingRows, "The stemming table has not been changed");
    }

    /// <summary>
    /// Test FreeTextSearch with stemming on SQLite of a property declared on a derived type, with the stemming table set on the base type.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// With table-per-hierarchy inheritance the types share one table, so the base type's stemming table is the derived type's too.
    /// "Apples" only matches "Apple" with stemming.
    /// </remarks>
    [TestMethod]
    public async Task FreeTextSearch_SqliteDerivedTypeProperty_UsesBaseTypeStemmingTable()
    {
        // ARRANGE
        const string tableName = "FreeTextHierarchy";
        const string stemmingTableName = $"{tableName}_Stemming";
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType: DatabaseTypes.Sqlite,
            useFreeTextSearch: true,
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.Entity<FreeTextBase>()
                    .ToTable(tableName, table => table.ExcludeFromMigrations())
                    .SetStemmingTable(stemmingTableName)
                    .Property(e => e.Id)
                    .HasColumnName("ROWID");

                modelBuilder.Entity<FreeTextDerived>();
            })
            .ConfigureAwait(false);

        await CreateFreeTextTablesAsync(
            context,
            tableName,
            "Discriminator, FreeTextField, DerivedField",
            $"'{nameof(FreeTextDerived)}', 'Pear', 'Apple'",
            cancellationToken)
            .ConfigureAwait(false);

        IQueryable<FreeTextDerived> query = context.Set<FreeTextDerived>().Where(e => EF.Functions.FreeTextSearch(e.DerivedField!, "Apples", true));

        // ACT
        string sql = query.ToQueryString();
        List<FreeTextDerived> rows = await query.ToListAsync(cancellationToken).ConfigureAwait(false);

        // ASSERT
        Assert.Contains(@$"""{stemmingTableName}"" AS", sql, "Stemming table not searched");
        Assert.HasCount(1, rows, "Invalid count");
        Assert.AreEqual("Apple", rows[0].DerivedField, "Unexpected field value");
    }

    /// <summary>
    /// Test FreeTextSearch with stemming on SQLite of a property of an owned type or a complex type, with the stemming table set on the owner.
    /// </summary>
    /// <param name="owned"><see langword="true"/> for an owned type (<c>OwnsOne</c>), <see langword="false"/> for a complex type (<c>ComplexProperty</c>).</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The owned type or complex type is stored in its owner's table, so the owner's stemming table is used. An owned type's builder isn't an
    /// <see cref="EntityTypeBuilder{TEntity}"/>, so the stemming table can't be set on it. "Apples" only matches "Apple" with stemming.
    /// </remarks>
    [TestMethod]
    [DataRow(true, DisplayName = "SqliteOwnedOrComplexTypeProperty Owned type")]
    [DataRow(false, DisplayName = "SqliteOwnedOrComplexTypeProperty Complex type")]
    public async Task FreeTextSearch_SqliteOwnedOrComplexTypeProperty_UsesOwnerStemmingTable(bool owned)
    {
        // ARRANGE
        const string tableName = "FreeTextParts";
        const string stemmingTableName = $"{tableName}_Stemming";
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType: DatabaseTypes.Sqlite,
            useFreeTextSearch: true,
            customModelCreationActions: modelBuilder =>
            {
                EntityTypeBuilder<FreeTextWithPart> builder = modelBuilder.Entity<FreeTextWithPart>()
                    .ToTable(tableName, table => table.ExcludeFromMigrations())
                    .SetStemmingTable(stemmingTableName);

                builder.Property(e => e.Id).HasColumnName("ROWID");

                if (owned)
                {
                    builder.OwnsOne(e => e.Part);
                }
                else
                {
                    builder.ComplexProperty(e => e.Part);
                }
            })
            .ConfigureAwait(false);

        await CreateFreeTextTablesAsync(context, tableName, "Part_Text", "'Apple'", cancellationToken).ConfigureAwait(false);

        IQueryable<FreeTextWithPart> query = context.Set<FreeTextWithPart>().Where(e => EF.Functions.FreeTextSearch(e.Part.Text!, "Apples", true));

        // ACT
        string sql = query.ToQueryString();
        List<FreeTextWithPart> rows = await query.ToListAsync(cancellationToken).ConfigureAwait(false);

        // ASSERT
        Assert.Contains(@$"""{stemmingTableName}"" AS", sql, "Stemming table not searched");
        Assert.HasCount(1, rows, "Invalid count");
        Assert.AreEqual("Apple", rows[0].Part.Text, "Unexpected field value");
    }

    /// <summary>
    /// Test FreeTextSearch with stemming on SQLite of a table with different stemming tables set on the types stored in it.
    /// </summary>
    /// <remarks>
    /// The stemming table replaces the whole table, so a table can only have one. The SQL is generated without being run, so this test does not
    /// need a database.
    /// </remarks>
    [TestMethod]
    public void FreeTextSearch_SqliteDifferentStemmingTablesOnOneTable_ThrowsInvalidOperationException()
    {
        // ARRANGE
        using Context context = new(
            DatabaseTypes.Sqlite,
            DatabaseUtils.GetDummyConnectionString(DatabaseTypes.Sqlite),
            useFreeTextSearch: true,
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.Entity<FreeTextBase>()
                    .ToTable("FreeTextHierarchy")
                    .SetStemmingTable("FreeTextHierarchy_Stemming");

                modelBuilder.Entity<FreeTextDerived>()
                    .SetStemmingTable("FreeTextHierarchy_OtherStemming");
            });

        IQueryable<FreeTextDerived> query = context.Set<FreeTextDerived>().Where(e => EF.Functions.FreeTextSearch(e.DerivedField!, "Apples", true));

        // ACT / ASSERT
        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(() => query.ToQueryString(), "Unexpected exception");

        Assert.Contains("more than one stemming table", exception.Message, "Unexpected exception message");
    }

    /// <summary>
    /// Test FreeTextSearch with stemming on SQLite of a table with the same stemming table set on the types stored in it, in a different case.
    /// </summary>
    /// <remarks>
    /// SQLite table names aren't case sensitive, so both name the same stemming table. The SQL is generated without being run, so this test does
    /// not need a database.
    /// </remarks>
    [TestMethod]
    public void FreeTextSearch_SqliteSameStemmingTableDifferentCase_SearchesStemmingTable()
    {
        // ARRANGE
        using Context context = new(
            DatabaseTypes.Sqlite,
            DatabaseUtils.GetDummyConnectionString(DatabaseTypes.Sqlite),
            useFreeTextSearch: true,
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.Entity<FreeTextBase>()
                    .ToTable("FreeTextHierarchy")
                    .SetStemmingTable("FreeTextHierarchy_Stemming");

                modelBuilder.Entity<FreeTextDerived>()
                    .SetStemmingTable("freetexthierarchy_stemming");
            });

        IQueryable<FreeTextDerived> query = context.Set<FreeTextDerived>().Where(e => EF.Functions.FreeTextSearch(e.DerivedField!, "Apples", true));

        // ACT
        string sql = query.ToQueryString();

        // ASSERT
        Assert.Contains(@"""FreeTextHierarchy_Stemming"" AS", sql, StringComparison.OrdinalIgnoreCase, "Stemming table not searched");
    }

    /// <summary>
    /// Test FreeTextSearch with a useStemming or languageTerm argument that comes from the row rather than a constant or variable.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="connectionString">A connection string for the database type (no connection is opened).</param>
    /// <param name="argumentName">The name of the argument that isn't a constant.</param>
    /// <remarks>
    /// Both arguments change the shape of the SQL, so they can't come from the row. The SQL is generated without being run, so this test does not
    /// need a database.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, "Data Source=:memory:", "useStemming", DisplayName = $"NonConstantArgument {DatabaseTypes.Sqlite} useStemming")]
    [DataRow(DatabaseTypes.Sqlite, "Data Source=:memory:", "languageTerm", DisplayName = $"NonConstantArgument {DatabaseTypes.Sqlite} languageTerm")]
    [DataRow(DatabaseTypes.SqlServer, "Server=localhost;Initial Catalog=Dummy", "useStemming", DisplayName = $"NonConstantArgument {DatabaseTypes.SqlServer} useStemming")]
    [DataRow(DatabaseTypes.SqlServer, "Server=localhost;Initial Catalog=Dummy", "languageTerm", DisplayName = $"NonConstantArgument {DatabaseTypes.SqlServer} languageTerm")]
    public void FreeTextSearch_NonConstantArgument_ThrowsInvalidOperationException(string databaseType, string connectionString, string argumentName)
    {
        // ARRANGE
        using Context context = new(databaseType, connectionString, useFreeTextSearch: true);

        IQueryable<FreeText> query = argumentName == "useStemming"
            ? context.TestFreeText.Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "Apple", e.Id > 1))
            : context.TestFreeText.Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "Apple", (int)e.Id));

        // ACT / ASSERT
        InvalidOperationException exception = Assert.ThrowsExactly<InvalidOperationException>(() => query.ToQueryString(), "Unexpected exception");

        Assert.Contains($"The {argumentName} argument of FreeTextSearch must be a constant", exception.Message, "Unexpected exception message");
    }

    #endregion FreeTextSearch tests

    #region private methods

    /// <summary>
    /// Create a SQLite FTS table and its stemming table (named <paramref name="tableName"/>_Stemming), each with one row.
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="columns">The column names, separated by commas.</param>
    /// <param name="values">The row's values as SQL literals, separated by commas.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    private static async Task CreateFreeTextTablesAsync(Context context, string tableName, string columns, string values, CancellationToken cancellationToken)
    {
        string sql =
@$"
CREATE VIRTUAL TABLE {tableName} USING FTS5 (
    {columns},
    tokenize = 'unicode61 remove_diacritics 2'
);

CREATE VIRTUAL TABLE {tableName}_Stemming USING FTS5 (
    {columns},
    tokenize = 'porter unicode61 remove_diacritics 2'
);

INSERT INTO {tableName} ({columns}) VALUES ({values});
INSERT INTO {tableName}_Stemming ({columns}) VALUES ({values});";

        await context.Database.ExecuteSqlRawAsync(sql, cancellationToken).ConfigureAwait(false);
    }

    #endregion private methods
}