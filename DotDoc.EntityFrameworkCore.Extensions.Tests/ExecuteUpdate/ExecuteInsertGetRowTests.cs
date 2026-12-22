// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using DotDoc.EntityFrameworkCore.Extensions.ExecuteUpdate;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Data;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model.ExecuteUpdate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using System.Data.Common;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.ExecuteUpdate;

/// <summary>
/// Tests for ExecuteInsertGetRow extensions.
/// </summary>
[TestClass]
public class ExecuteInsertGetRowTests
{
    #region private fields

    /// <summary>
    /// The MSTest <see cref="TestContext"/> for the current test.
    /// </summary>
    private readonly TestContext _testContext;

    #endregion private fields

    #region public constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecuteInsertGetRowTests"/> class.
    /// </summary>
    /// <param name="testContext">The MSTest test context.</param>
    public ExecuteInsertGetRowTests(TestContext testContext)
    {
        this._testContext = testContext;
    }

    #endregion public constructors

    #region ExecuteInsertGetRowAsync tests

    /// <summary>
    /// Test ExecuteInsertGetRowAsync with Null IQueryable source parameter.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task ExecuteInsertGetRowAsync_NullSource_ThrowsArgumentNullException()
    {
        // ARRANGE
        IQueryable<TestTable1> source = null!;
        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => { });

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => source.ExecuteInsertGetRowAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync with Null UpdateSettersBuilder setPropertyCalls parameter.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task ExecuteInsertGetRowAsync_NullSetPropertyCalls_ThrowsArgumentNullException()
    {
        // ARRANGE
        IQueryable<TestTable1> source = Array.Empty<TestTable1>().AsQueryable();
        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = null!;

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => source.ExecuteInsertGetRowAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync with a query that is not an EF Core query.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task ExecuteInsertGetRowAsync_NonEfCoreSource_ThrowsArgumentException()
    {
        // ARRANGE
        IQueryable<TestTable1> source = Array.Empty<TestTable1>().AsQueryable();
        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, "Inserted TestValue"));

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => source.ExecuteInsertGetRowAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"Setters {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"Setters {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_Setters_InsertsAndReturnsRow(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType: databaseType,
            customConfigurationActions: (optionsBuilder) =>
            {
                optionsBuilder.UseExecuteUpdateExtensions();
            })
            .ConfigureAwait(false);

        long id = 1;
        string value = "TestValue";

        // ACT
        TestTable1 row = await context.TestTable1.ExecuteInsertGetRowAsync(
            builder =>
            {
                builder.SetProperty(e => e.TestField, value);
            },
            this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.IsNotNull(row, "No row returned");
        Assert.AreEqual(id, row.Id, "Unexpected Id value");
        Assert.AreEqual(value, row.TestField, "Unexpected field value");

        List<TestTable1> storedRows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(1, storedRows, "Unexpected number of rows in the table");
        Assert.AreEqual(id, storedRows[0].Id, "Unexpected stored Id value");
        Assert.AreEqual(value, storedRows[0].TestField, "Unexpected stored field value");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync when another ExecuteUpdate call is in progress on the DbContext.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The context's <see cref="ExecuteUpdateState"/> only holds a query type while a call is running, so one already being set means
    /// another call is in progress. The call must throw without inserting anything, and must leave the other call's state alone.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"CallInProgress {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"CallInProgress {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_CallInProgress_ThrowsInvalidOperationException(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, "TestValue"));

        ExecuteUpdateState state = context.GetService<ExecuteUpdateState>();
        state.SetQueryType(QueryType.DeleteGetRows);

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => context.TestTable1.ExecuteInsertGetRowAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);

        Assert.AreEqual(QueryType.DeleteGetRows, state.QueryType, "The state of the call in progress has been changed.");

        await state.ResetStateAsync(this._testContext.CancellationToken).ConfigureAwait(false);

        int rowCount = await context.TestTable1.CountAsync(this._testContext.CancellationToken).ConfigureAwait(false);
        Assert.AreEqual(0, rowCount, "Unexpected count");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync with a source that has a Where clause.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>An insert can't have a Where clause, so it must be rejected rather than run as an update.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"SourceWithWhere {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"SourceWithWhere {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_SourceWithWhere_ThrowsInvalidOperationException(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType: databaseType,
            customConfigurationActions: (optionsBuilder) =>
            {
                optionsBuilder.UseExecuteUpdateExtensions();
            })
            .ConfigureAwait(false);

        long id = 1;
        string originalValue = "Original TestValue";
        string insertedValue = "Inserted TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 1, this._testContext.CancellationToken).ConfigureAwait(false);

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == id);

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => source.ExecuteInsertGetRowAsync(
                builder =>
                {
                    builder.SetProperty(e => e.TestField, insertedValue);
                },
                this._testContext.CancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.Contains($"{nameof(ExecuteUpdateExtensions.ExecuteInsertGetRowAsync)} inserts a row", exception.Message, "Unexpected exception message");
        Assert.Contains("must be called on the table itself", exception.Message, "Unexpected exception message");
        Assert.DoesNotContain("bug in your EF Core provider", exception.Message, "Unexpected exception message");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected count");
        Assert.AreEqual(originalValue, rows[0].TestField, "Unexpected field value");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync passes on the database exception when the insert fails.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The second insert breaks the unique index on <see cref="TestTable2.TestField"/>. The context's <see cref="ExecuteUpdateState"/>
    /// must still be cleared, so that a later call on the same context works.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"InsertFails {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"InsertFails {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_InsertFails_ThrowsDbException(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType: databaseType,
            customConfigurationActions: (optionsBuilder) =>
            {
                optionsBuilder.UseExecuteUpdateExtensions();
            })
            .ConfigureAwait(false);

        string value = "TestValue";
        Action<UpdateSettersBuilder<TestTable2>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, value));

        await context.TestTable2.ExecuteInsertGetRowAsync(setPropertyCalls, this._testContext.CancellationToken).ConfigureAwait(false);

        // ACT / ASSERT
        await Assert.ThrowsAsync<DbException>(() => context.TestTable2.ExecuteInsertGetRowAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);

        ExecuteUpdateTestUtils.AssertStateCleared(context);

        List<TestTable2> rows = await context.TestTable2
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected count");

        string otherValue = "Other TestValue";
        TestTable2 row = await context.TestTable2.ExecuteInsertGetRowAsync(builder => builder.SetProperty(e => e.TestField, otherValue), this._testContext.CancellationToken).ConfigureAwait(false);

        Assert.AreEqual(otherValue, row.TestField, "Unexpected field value after the failed insert");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync with a database provider that is not relational.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Uses the EF Core in-memory provider, which is not relational.</remarks>
    [TestMethod]
    public async Task ExecuteInsertGetRowAsync_NonRelationalProvider_ThrowsInvalidOperationException()
    {
        // ARRANGE
        DbContextOptions<PooledContext> options = new DbContextOptionsBuilder<PooledContext>()
            .UseInMemoryDatabase(nameof(this.ExecuteInsertGetRowAsync_NonRelationalProvider_ThrowsInvalidOperationException))
            .Options;

        using PooledContext context = new(options);

        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, "Inserted TestValue"));

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => context.TestTable1.ExecuteInsertGetRowAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);

        Assert.Contains("is not a relational provider", exception.Message, "Unexpected exception message");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync without UseExecuteUpdateExtensions.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Without the extensions the insert would run as an update of every row, so it must throw before anything is changed.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"NoUseExecuteUpdateExtensions {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"NoUseExecuteUpdateExtensions {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_NoUseExecuteUpdateExtensions_ThrowsInvalidOperationException(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, databaseType).ConfigureAwait(false);

        string originalValue = "Original TestValue";
        string insertedValue = "Inserted TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 5, this._testContext.CancellationToken).ConfigureAwait(false);

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => context.TestTable1.ExecuteInsertGetRowAsync(
                builder =>
                {
                    builder.SetProperty(e => e.TestField, insertedValue);
                },
                this._testContext.CancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.Contains(nameof(ExecuteUpdateExtensions.UseExecuteUpdateExtensions), exception.Message, "Unexpected exception message");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(5, rows, "Unexpected count");
        Assert.IsTrue(rows.All(r => r.TestField == originalValue), "Existing rows have been changed");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync without the RETURNING (SQLite) / OUTPUT (SQL Server) clause.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>The inserted row can only be returned with the clause, so it must throw before anything is inserted.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"NoReturningClause {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"NoReturningClause {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_NoReturningClause_ThrowsNotSupportedException(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.TurnOffReturningClause(modelBuilder, databaseType))
            .ConfigureAwait(false);

        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, "TestValue"));

        // ACT / ASSERT
        NotSupportedException exception = await Assert.ThrowsExactlyAsync<NotSupportedException>(() => context.TestTable1.ExecuteInsertGetRowAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);

        ExecuteUpdateTestUtils.AssertReturningClauseNotUsedException(exception, databaseType, nameof(ExecuteUpdateExtensions.ExecuteInsertGetRowAsync));
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        int rowCount = await context.TestTable1.CountAsync(this._testContext.CancellationToken).ConfigureAwait(false);
        Assert.AreEqual(0, rowCount, "Unexpected count");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync with braces in the SQL.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The captured SQL is run again with FromSqlRaw, which treats braces as placeholders, so they must be escaped. An insert can't have
    /// a Where clause, so the braces are in a tag, which is written into the SQL as it is. Unescaped, the tag throws a FormatException.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"BracesInSql {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"BracesInSql {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_BracesInSql_ReturnsInsertedRow(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string value = "{0} }{";

        // ACT
        TestTable1 row = await context.TestTable1
            .TagWith("Tag with braces { } {0} }{")
            .ExecuteInsertGetRowAsync(builder => builder.SetProperty(e => e.TestField, value), cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.AreEqual(value, row.TestField, "Unexpected field value returned");

        List<string> rows = await context.TestTable1
            .Select(e => e.TestField)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected number of rows in the table");
        Assert.AreEqual(value, rows[0], "Unexpected row in the table");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync on an entity with a renamed column and a value converter.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The inserted row must be read with the entity's mapping: <see cref="MappedEntity.Name"/> is in the <c>name_col</c> column and
    /// <see cref="MappedEntity.Day"/> is stored as a string. The entity has a query filter, which the insert ignores.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"RenamedColumnAndConverter {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"RenamedColumnAndConverter {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_RenamedColumnAndConverter_ReturnsInsertedRow(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddMappedEntities)
            .ConfigureAwait(false);

        // ACT
        MappedEntity row = await context.Set<MappedEntity>()
            .ExecuteInsertGetRowAsync(
                builder => builder
                    .SetProperty(e => e.Name, "Monday")
                    .SetProperty(e => e.Day, DayOfWeek.Monday)
                    .SetProperty(e => e.IsDeleted, false),
                cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.AreEqual("Monday", row.Name, "Unexpected name");
        Assert.AreEqual(DayOfWeek.Monday, row.Day, "Unexpected day");

        MappedEntity saved = await context.Set<MappedEntity>()
            .AsNoTracking()
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);

        Assert.AreEqual(row.Id, saved.Id, "Unexpected Id");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync on an entity with an owned type.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>EF Core can't read an owned type from the inserted row, so it must throw before anything is inserted.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"OwnedType {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"OwnedType {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_OwnedType_ThrowsNotSupportedException(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.AddCustomer(modelBuilder, owned: true))
            .ConfigureAwait(false);

        // ACT / ASSERT
        NotSupportedException exception = await Assert.ThrowsExactlyAsync<NotSupportedException>(
            () => context.Set<Customer>().ExecuteInsertGetRowAsync(builder => builder.SetProperty(e => e.Name, "Fred"), cancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.AreEqual("ExecuteInsertGetRowAsync does not support entity types with owned types (Customer.Address).", exception.Message, "Unexpected exception message");
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        int rowCount = await context.Set<Customer>().CountAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual(0, rowCount, "Unexpected count");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync on an entity type in an inheritance hierarchy mapped with TPT or TPC.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="tablePerConcreteType"><see langword="true"/> for TPC, <see langword="false"/> for TPT.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>EF Core can't read the inserted row of a hierarchy without a discriminator, so it must throw before anything is inserted.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.Sqlite} TPT")]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.Sqlite} TPC")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.SqlServer} TPT")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.SqlServer} TPC")]
    public async Task ExecuteInsertGetRowAsync_TptOrTpcInheritance_ThrowsNotSupportedException(string databaseType, bool tablePerConcreteType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.AddAnimals(modelBuilder, tablePerConcreteType))
            .ConfigureAwait(false);

        // ACT / ASSERT
        NotSupportedException exception = await Assert.ThrowsExactlyAsync<NotSupportedException>(
            () => context.Set<Dog>().ExecuteInsertGetRowAsync(builder => builder.SetProperty(e => e.Name, "Rex"), cancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.AreEqual("ExecuteInsertGetRowAsync does not support entity types in an inheritance hierarchy mapped with TPT or TPC (Animal).", exception.Message, "Unexpected exception message");
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        int rowCount = await context.Set<Dog>().CountAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual(0, rowCount, "Unexpected count");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync on an entity with a complex type.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>A complex type is stored in the entity's own columns, so it's read from the inserted row.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"ComplexType {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"ComplexType {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_ComplexType_ReturnsInsertedRow(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.AddCustomer(modelBuilder, owned: false))
            .ConfigureAwait(false);

        // ACT
        Customer row = await context.Set<Customer>()
            .ExecuteInsertGetRowAsync(
                builder => builder
                    .SetProperty(e => e.Name, "Fred")
                    .SetProperty(e => e.Address.City, "Paris"),
                cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.AreEqual("Fred", row.Name, "Unexpected name");
        Assert.AreEqual("Paris", row.Address.City, "Unexpected city");

        int rowCount = await context.Set<Customer>().CountAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual(1, rowCount, "Unexpected count");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync on an entity type with a global query filter.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>EF Core adds a global query filter to the query as a Where, which an insert can't have, so the insert must ignore it.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"GlobalQueryFilter {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"GlobalQueryFilter {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_GlobalQueryFilter_ReturnsInsertedRow(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => modelBuilder.Entity<TestTable1>().HasQueryFilter(e => e.TestField != "Hidden TestValue"))
            .ConfigureAwait(false);

        string insertedValue = "Inserted TestValue";

        // ACT
        TestTable1 row = await context.TestTable1
            .ExecuteInsertGetRowAsync(
                builder => builder.SetProperty(e => e.TestField, insertedValue),
                cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.AreEqual(insertedValue, row.TestField, "Unexpected field value");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected count");
        Assert.AreEqual(row.Id, rows[0].Id, "The row returned isn't the row inserted");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync on a derived type of a table-per-hierarchy inheritance hierarchy.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// EF Core adds a filter on the discriminator to a query on a derived type, which the insert must allow, and the discriminator must be
    /// written so the row is returned (and reads back) as the derived type.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"TphDerivedType {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"TphDerivedType {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_TphDerivedType_ReturnsInsertedRow(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddMappedEntities)
            .ConfigureAwait(false);

        // ACT
        Dog row = await context.Set<Dog>()
            .ExecuteInsertGetRowAsync(
                builder => builder
                    .SetProperty(e => e.Name, "Rex")
                    .SetProperty(e => e.Breed, "Collie"),
                cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.AreEqual("Rex", row.Name, "Unexpected name");
        Assert.AreEqual("Collie", row.Breed, "Unexpected breed");

        List<Animal> rows = await context.Set<Animal>().AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected count");
        Assert.AreEqual(typeof(Dog), rows[0].GetType(), "The row was not read back as a Dog");
        Assert.AreEqual(row.Id, rows[0].Id, "The row returned isn't the row inserted");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync on the base type of a table-per-hierarchy inheritance hierarchy with a Where that tests for a derived type.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The Where gives the same SQL as EF Core's own filter on a derived type, but isn't the filter for the type being inserted (Animal), so it
    /// must be rejected rather than ignored, which inserted an Animal.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_TphWhereTestsDerivedType_ThrowsInvalidOperationException(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddMappedEntities)
            .ConfigureAwait(false);

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => context.Set<Animal>()
                .Where(e => e is Dog)
                .ExecuteInsertGetRowAsync(builder => builder.SetProperty(e => e.Name, "Rex"), cancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.Contains("must be called on the table itself", exception.Message, "Unexpected exception message");
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        int rowCount = await context.Set<Animal>().CountAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual(0, rowCount, "Unexpected count");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync on an abstract entity type.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>EF Core can't create an instance of an abstract type, so the row couldn't be returned. It must throw before anything is inserted.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"AbstractType {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"AbstractType {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_AbstractType_ThrowsInvalidOperationException(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddVehicles)
            .ConfigureAwait(false);

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => context.Set<Vehicle>().ExecuteInsertGetRowAsync(builder => builder.SetProperty(e => e.Name, "Van"), cancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.AreEqual("ExecuteInsertGetRowAsync can't insert a row of Vehicle, as it's an abstract type.", exception.Message, "Unexpected exception message");
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        int rowCount = await context.Set<Vehicle>().CountAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual(0, rowCount, "Unexpected count");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync on an entity type with a navigation the model includes automatically (<c>AutoInclude</c>).
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Including it would join the related rows to the inserted row, which EF Core can't do to a statement with RETURNING / OUTPUT, so it's left out.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"AutoIncludedNavigation {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"AutoIncludedNavigation {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_AutoIncludedNavigation_ReturnsInsertedRow(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddAutoIncludedNavigation)
            .ConfigureAwait(false);

        // ACT
        NavigationParent row = await context.Set<NavigationParent>()
            .ExecuteInsertGetRowAsync(builder => builder.SetProperty(e => e.Name, "Parent"), cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.AreEqual("Parent", row.Name, "Unexpected name");

        NavigationParent stored = await context.Set<NavigationParent>().AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual(row.Id, stored.Id, "The row returned isn't the row inserted");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync with a value that reads a column.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>An insert has no row to read a column from, so it must throw a clear exception before anything is run, rather than the database's own error.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"ValueReadsColumn {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"ValueReadsColumn {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_ValueReadsColumn_ThrowsInvalidOperationException(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        await DatabaseUtils.CreateTestTableEntriesAsync(context, "Original TestValue", 1, cancellationToken).ConfigureAwait(false);

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => context.TestTable1.ExecuteInsertGetRowAsync(builder => builder.SetProperty(e => e.TestField, e => e.TestField + " Copy"), cancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.AreEqual(ExecuteUpdateTestUtils.GetValueReadsColumnMessage(nameof(ExecuteUpdateExtensions.ExecuteInsertGetRowAsync)), exception.Message, "Unexpected exception message");
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        int rowCount = await context.TestTable1.CountAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual(1, rowCount, "A row was inserted");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync on a shared type entity (a property bag).
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>A shared type entity is only known by its name, which must be found from the query.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"SharedTypeEntity {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"SharedTypeEntity {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_SharedTypeEntity_ReturnsInsertedRow(string databaseType)
    {
        // ARRANGE
        const string propertyBagTableName = "PropertyBag";
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.SharedTypeEntity<Dictionary<string, object>>(propertyBagTableName, builder =>
                {
                    builder.Property<long>("Id").ValueGeneratedNever();
                    builder.Property<string>("Name").HasMaxLength(256);
                    builder.HasKey("Id");
                });
            })
            .ConfigureAwait(false);

        DbSet<Dictionary<string, object>> propertyBags = context.Set<Dictionary<string, object>>(propertyBagTableName);

        // ACT
        Dictionary<string, object> row = await propertyBags
            .ExecuteInsertGetRowAsync(
                builder => builder
                    .SetProperty(e => EF.Property<long>(e, "Id"), 1L)
                    .SetProperty(e => EF.Property<string>(e, "Name"), "Bag"),
                cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.AreEqual(1L, row["Id"], "Unexpected Id");
        Assert.AreEqual("Bag", row["Name"], "Unexpected name");

        int rowCount = await propertyBags.CountAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual(1, rowCount, "Unexpected count");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync on SQLite waits for another connection that is reading the database.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Outside a transaction, SQLite commits an INSERT ... RETURNING as its row is read, and Microsoft.Data.Sqlite doesn't wait for the
    /// reader to finish then, so the call would fail at once with "database is locked".
    /// </remarks>
    [TestMethod]
    public async Task ExecuteInsertGetRowAsync_SqliteWhileAnotherConnectionReads_WaitsAndInsertsRow()
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.Sqlite,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string value = "TestValue";

        Task readLockReleased = ExecuteUpdateTestUtils.HoldSqliteReadLock(this._testContext, TimeSpan.FromSeconds(1));

        // ACT
        TestTable1 row = await context.TestTable1
            .ExecuteInsertGetRowAsync(builder => builder.SetProperty(e => e.TestField, value), this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        await readLockReleased.ConfigureAwait(false);

        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");
        Assert.AreEqual(value, row.TestField, "Unexpected field value");

        List<TestTable1> storedRows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(1, storedRows, "The row has not been inserted");
        Assert.AreEqual(row.Id, storedRows[0].Id, "Unexpected stored Id value");
    }

    /// <summary>
    /// Test ExecuteInsertGetRowAsync cancelled after the insert has run, but before its row has been read, inserts nothing.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Outside a transaction, SQL Server commits the insert before its row is returned, so the row would be inserted without being returned.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"CancelledBeforeRowRead {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"CancelledBeforeRowRead {DatabaseTypes.SqlServer}")]
    public async Task ExecuteInsertGetRowAsync_CancelledBeforeRowRead_InsertsNothing(string databaseType)
    {
        // ARRANGE
        CancellingReaderInterceptor interceptor = new();

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder
                .UseExecuteUpdateExtensions()
                .AddInterceptors(interceptor))
            .ConfigureAwait(false);

        using CancellationTokenSource cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(this._testContext.CancellationToken);
        interceptor.CancelAfterNextReader(cancellationTokenSource);

        // ACT / ASSERT
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => context.TestTable1.ExecuteInsertGetRowAsync(builder => builder.SetProperty(e => e.TestField, "Inserted TestValue"), cancellationTokenSource.Token),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.IsTrue(interceptor.HasCancelled, "The token was not cancelled");
        ExecuteUpdateTestUtils.AssertStateCleared(context);
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        int rowCount = await context.TestTable1.CountAsync(this._testContext.CancellationToken).ConfigureAwait(false);
        Assert.AreEqual(0, rowCount, "The row has been inserted");
    }

    #endregion ExecuteInsertGetRowAsync tests
}
