// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using DotDoc.EntityFrameworkCore.Extensions.ExecuteUpdate;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Data;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model.ExecuteUpdate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Logging;
using System.Data.Common;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.ExecuteUpdate;

/// <summary>
/// Tests for ExecuteUpdateGetRows extensions.
/// </summary>
[TestClass]
public class ExecuteUpdateGetRowsTests
{
    #region private fields

    /// <summary>
    /// The MSTest <see cref="TestContext"/> for the current test.
    /// </summary>
    private readonly TestContext _testContext;

    #endregion private fields

    #region public constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecuteUpdateGetRowsTests"/> class.
    /// </summary>
    /// <param name="testContext">The MSTest test context.</param>
    public ExecuteUpdateGetRowsTests(TestContext testContext)
    {
        this._testContext = testContext;
    }

    #endregion public constructors

    #region ExecuteUpdateGetRowsAsync tests

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync with Null IQueryable source parameter.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task ExecuteUpdateGetRowsAsync_NullSource_ThrowsArgumentNullException()
    {
        // ARRANGE
        IQueryable<TestTable1> source = null!;
        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => { });

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => source.ExecuteUpdateGetRowsAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync with Null UpdateSettersBuilder setPropertyCalls parameter.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task ExecuteUpdateGetRowsAsync_NullSetPropertyCalls_ThrowsArgumentNullException()
    {
        // ARRANGE
        IQueryable<TestTable1> source = Array.Empty<TestTable1>().AsQueryable();
        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = null!;

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => source.ExecuteUpdateGetRowsAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync with a query that is not an EF Core query.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task ExecuteUpdateGetRowsAsync_NonEfCoreSource_ThrowsArgumentException()
    {
        // ARRANGE
        IQueryable<TestTable1> source = Array.Empty<TestTable1>().AsQueryable();
        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, "Updated TestValue"));

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => source.ExecuteUpdateGetRowsAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="count">Number of records to update.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, 0, DisplayName = $"Where {DatabaseTypes.Sqlite} 0 Records")]
    [DataRow(DatabaseTypes.Sqlite, 1, DisplayName = $"Where {DatabaseTypes.Sqlite} 1 Record")]
    [DataRow(DatabaseTypes.Sqlite, 10, DisplayName = $"Where {DatabaseTypes.Sqlite} 10 Records")]
    [DataRow(DatabaseTypes.SqlServer, 0, DisplayName = $"Where {DatabaseTypes.SqlServer} 0 Records")]
    [DataRow(DatabaseTypes.SqlServer, 1, DisplayName = $"Where {DatabaseTypes.SqlServer} 1 Record")]
    [DataRow(DatabaseTypes.SqlServer, 10, DisplayName = $"Where {DatabaseTypes.SqlServer} 10 Records")]
    public async Task ExecuteUpdateGetRowsAsync_Where_UpdatesAndReturnsMatchingRows(string databaseType, int count)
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

        string originalValue = "Original TestValue";
        string updatedValue = "Updated TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, (count + 1) * 10, this._testContext.CancellationToken).ConfigureAwait(false);

        long startId = 2;
        long endId = startId + count;

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id >= startId && e.Id < endId);

        // ACT
        IList<TestTable1> rows = await source.ExecuteUpdateGetRowsAsync(
            builder =>
            {
                builder.SetProperty(e => e.TestField, updatedValue);
            },
            this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.HasCount(count, rows, "Invalid count");

        long id = startId;
        foreach (TestTable1 row in rows.OrderBy(r => r.Id))
        {
            Assert.AreEqual(id, row.Id, "Unexpected Id value");
            Assert.AreEqual(updatedValue, row.TestField, "Unexpected field value");

            id++;
        }

        List<TestTable1> storedRows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount((count + 1) * 10, storedRows, "Unexpected number of rows in the table");
        Assert.IsTrue(storedRows.Where(r => r.Id >= startId && r.Id < endId).All(r => r.TestField == updatedValue), "Matching rows have not been updated in the table");
        Assert.IsTrue(storedRows.Where(r => r.Id < startId || r.Id >= endId).All(r => r.TestField == originalValue), "Rows outside the query have been updated");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync when another ExecuteUpdate call is in progress on the DbContext.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The context's <see cref="ExecuteUpdateState"/> only holds a query type while a call is running, so one already being set means
    /// another call is in progress. The call must throw without updating anything, and must leave the other call's state alone.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"CallInProgress {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"CallInProgress {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_CallInProgress_ThrowsInvalidOperationException(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string originalValue = "Original TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 5, this._testContext.CancellationToken).ConfigureAwait(false);

        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, "Updated TestValue"));

        ExecuteUpdateState state = context.GetService<ExecuteUpdateState>();
        state.SetQueryType(QueryType.InsertGetRow);

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => context.TestTable1.ExecuteUpdateGetRowsAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);

        Assert.AreEqual(QueryType.InsertGetRow, state.QueryType, "The state of the call in progress has been changed.");

        await state.ResetStateAsync(this._testContext.CancellationToken).ConfigureAwait(false);

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.IsTrue(rows.All(r => r.TestField == originalValue), "Rows have been updated");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync passes on the database exception when the update fails.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Setting every row to the same value breaks the unique index on <see cref="TestTable2.TestField"/>. The context's
    /// <see cref="ExecuteUpdateState"/> must still be cleared, so that a later call on the same context works.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"UpdateFails {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"UpdateFails {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_UpdateFails_ThrowsDbException(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        TestTable2 first = new() { TestField = "First TestValue" };
        context.Add(first);
        context.Add(new TestTable2 { TestField = "Second TestValue" });
        await context.SaveChangesAsync(this._testContext.CancellationToken).ConfigureAwait(false);

        string updatedValue = "Updated TestValue";

        // ACT / ASSERT
        await Assert.ThrowsAsync<DbException>(() => context.TestTable2.ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.TestField, updatedValue), this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);

        ExecuteUpdateTestUtils.AssertStateCleared(context);

        long firstId = first.Id;
        IList<TestTable2> rows = await context.TestTable2
            .Where(e => e.Id == firstId)
            .ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.TestField, updatedValue), this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected count after the failed update");
        Assert.AreEqual(updatedValue, rows[0].TestField, "Unexpected field value after the failed update");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync with a database provider that is not relational.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Uses the EF Core in-memory provider, which is not relational.</remarks>
    [TestMethod]
    public async Task ExecuteUpdateGetRowsAsync_NonRelationalProvider_ThrowsInvalidOperationException()
    {
        // ARRANGE
        DbContextOptions<PooledContext> options = new DbContextOptionsBuilder<PooledContext>()
            .UseInMemoryDatabase(nameof(this.ExecuteUpdateGetRowsAsync_NonRelationalProvider_ThrowsInvalidOperationException))
            .Options;

        using PooledContext context = new(options);

        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, "Updated TestValue"));

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => context.TestTable1.ExecuteUpdateGetRowsAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);

        Assert.Contains("is not a relational provider", exception.Message, "Unexpected exception message");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync without UseExecuteUpdateExtensions.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Without the extensions the update would run, then fail because no SQL was captured, so it must throw before anything is updated.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"NoUseExecuteUpdateExtensions {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"NoUseExecuteUpdateExtensions {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_NoUseExecuteUpdateExtensions_ThrowsInvalidOperationException(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, databaseType).ConfigureAwait(false);

        string originalValue = "Original TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 5, this._testContext.CancellationToken).ConfigureAwait(false);

        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, "Updated TestValue"));

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => context.TestTable1.ExecuteUpdateGetRowsAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);

        Assert.Contains(nameof(ExecuteUpdateExtensions.UseExecuteUpdateExtensions), exception.Message, "Unexpected exception message");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(5, rows, "Unexpected count");
        Assert.IsTrue(rows.All(r => r.TestField == originalValue), "Rows have been updated");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync without the RETURNING (SQLite) / OUTPUT (SQL Server) clause.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>The updated rows can only be returned with the clause, so it must throw before anything is updated.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"NoReturningClause {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"NoReturningClause {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_NoReturningClause_ThrowsNotSupportedException(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.TurnOffReturningClause(modelBuilder, databaseType))
            .ConfigureAwait(false);

        string originalValue = "Original TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 5, this._testContext.CancellationToken).ConfigureAwait(false);

        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, "Updated TestValue"));

        // ACT / ASSERT
        NotSupportedException exception = await Assert.ThrowsExactlyAsync<NotSupportedException>(() => context.TestTable1.ExecuteUpdateGetRowsAsync(setPropertyCalls, this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);

        ExecuteUpdateTestUtils.AssertReturningClauseNotUsedException(exception, databaseType, nameof(ExecuteUpdateExtensions.ExecuteUpdateGetRowsAsync));
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.IsTrue(rows.All(r => r.TestField == originalValue), "Rows have been updated");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync with braces in the SQL.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The captured SQL is run again with FromSqlRaw, which treats braces as placeholders, so they must be escaped. A string constant in a
    /// lambda and a tag are written into the SQL as they are. Unescaped, "}{" and the tag throw a FormatException, and "{0}" is replaced with
    /// the name of the first parameter, so the wrong rows are updated.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"BracesInSql {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"BracesInSql {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_BracesInSql_ReturnsUpdatedRows(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        TestTable1 first = new() { TestField = "{0} First" };
        TestTable1 second = new() { TestField = "{0} Second" };
        TestTable1 braces = new() { TestField = "}{" };
        TestTable1 other = new() { TestField = "Other" };

        context.TestTable1.AddRange(first, second, braces, other);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        long minId = 0;
        string updatedValue = "Updated TestValue";

        // ACT
        IList<TestTable1> placeholderRows = await context.TestTable1
            .Where(e => e.TestField.StartsWith("{0}") && e.Id > minId)
            .ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.TestField, updatedValue), cancellationToken)
            .ConfigureAwait(false);

        IList<TestTable1> braceRows = await context.TestTable1
            .TagWith("Tag with braces { } {0} }{")
            .Where(e => e.TestField == "}{")
            .ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.TestField, updatedValue), cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        List<long> placeholderIds = [.. placeholderRows.Select(r => r.Id).Order()];
        Assert.HasCount(2, placeholderIds, "Unexpected number of rows updated with {0}");
        Assert.AreEqual(first.Id, placeholderIds[0], "Unexpected first row updated with {0}");
        Assert.AreEqual(second.Id, placeholderIds[1], "Unexpected second row updated with {0}");

        Assert.HasCount(1, braceRows, "Unexpected number of rows updated with }{");
        Assert.AreEqual(braces.Id, braceRows[0].Id, "Unexpected row updated with }{");

        Assert.IsTrue(placeholderRows.Concat(braceRows).All(r => r.TestField == updatedValue), "Unexpected updated value returned");

        string otherValue = await context.TestTable1
            .Where(e => e.Id == other.Id)
            .Select(e => e.TestField)
            .SingleAsync(cancellationToken)
            .ConfigureAwait(false);

        Assert.AreEqual("Other", otherValue, "A row outside the filters has been updated");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync on an entity with a renamed column, a value converter and a query filter.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The updated rows must be read with the entity's mapping: <see cref="MappedEntity.Name"/> is in the <c>name_col</c> column and
    /// <see cref="MappedEntity.Day"/> is stored as a string. The query filter must stop a soft deleted row being updated, but not hide the
    /// rows the update soft deletes.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"RenamedColumnConverterAndFilter {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"RenamedColumnConverterAndFilter {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_RenamedColumnConverterAndFilter_ReturnsUpdatedRows(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddMappedEntities)
            .ConfigureAwait(false);

        context.AddRange(
            new MappedEntity { Name = "Monday", Day = DayOfWeek.Monday },
            new MappedEntity { Name = "Deleted", Day = DayOfWeek.Monday, IsDeleted = true },
            new MappedEntity { Name = "Friday", Day = DayOfWeek.Friday });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT
        IList<MappedEntity> rows = await context.Set<MappedEntity>()
            .Where(e => e.Day == DayOfWeek.Monday)
            .ExecuteUpdateGetRowsAsync(
                builder => builder
                    .SetProperty(e => e.Day, DayOfWeek.Sunday)
                    .SetProperty(e => e.IsDeleted, true),
                cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.HasCount(1, rows, "Invalid count");
        Assert.AreEqual("Monday", rows[0].Name, "Unexpected name");
        Assert.AreEqual(DayOfWeek.Sunday, rows[0].Day, "Unexpected day");
        Assert.IsTrue(rows[0].IsDeleted, "The row has not been soft deleted");

        List<MappedEntity> all = await context.Set<MappedEntity>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .OrderBy(e => e.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(3, all, "Unexpected number of rows");
        Assert.AreEqual(DayOfWeek.Monday, all[0].Day, "The soft deleted row has been updated");
        Assert.AreEqual(DayOfWeek.Friday, all[1].Day, "A row outside the filter has been updated");
        Assert.AreEqual(DayOfWeek.Sunday, all[2].Day, "The row has not been updated");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync on the base type of a table-per-hierarchy inheritance.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Each updated row must be returned as its own type, so a <see cref="Dog"/> keeps its <see cref="Dog.Breed"/>.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"TphBaseType {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"TphBaseType {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_TphBaseType_ReturnsRowsAsDerivedTypes(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddMappedEntities)
            .ConfigureAwait(false);

        context.AddRange(new Animal { Name = "Cat" }, new Dog { Name = "Rex", Breed = "Collie" });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT
        IList<Animal> rows = await context.Set<Animal>()
            .ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.Name, e => e.Name + " Updated"), cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.HasCount(2, rows, "Invalid count");

        Animal cat = rows.Single(r => r.Name == "Cat Updated");
        Assert.AreEqual(typeof(Animal), cat.GetType(), "Unexpected type of the base type row");

        Dog? dog = rows.Single(r => r.Name == "Rex Updated") as Dog;
        Assert.IsNotNull(dog, "The derived type row was not returned as a Dog");
        Assert.AreEqual("Collie", dog.Breed, "Unexpected breed");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync on a derived type of a table-per-hierarchy inheritance.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Only the rows of the derived type must be updated, and returned with the derived type's properties.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"TphDerivedType {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"TphDerivedType {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_TphDerivedType_ReturnsUpdatedRows(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddMappedEntities)
            .ConfigureAwait(false);

        context.AddRange(new Animal { Name = "Cat" }, new Dog { Name = "Rex", Breed = "Collie" });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT
        IList<Dog> rows = await context.Set<Dog>()
            .ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.Name, e => e.Name + " Updated"), cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.HasCount(1, rows, "Invalid count");
        Assert.AreEqual("Rex Updated", rows[0].Name, "Unexpected name");
        Assert.AreEqual("Collie", rows[0].Breed, "Unexpected breed");

        List<string> names = await context.Set<Animal>()
            .OrderBy(e => e.Name)
            .Select(e => e.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Assert.AreEqual("Cat,Rex Updated", string.Join(",", names), "Unexpected rows in the table");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync on a shared type entity (a property bag).
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>A shared type entity is only known by its name, which must be found from the query.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"SharedTypeEntity {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"SharedTypeEntity {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_SharedTypeEntity_ReturnsUpdatedRows(string databaseType)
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

        propertyBags.AddRange(
            new Dictionary<string, object> { ["Id"] = 1L, ["Name"] = "Bag" },
            new Dictionary<string, object> { ["Id"] = 2L, ["Name"] = "Other" });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT
        IList<Dictionary<string, object>> rows = await propertyBags
            .Where(e => EF.Property<string>(e, "Name") == "Bag")
            .ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => EF.Property<string>(e, "Name"), "Updated"), cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.HasCount(1, rows, "Invalid count");
        Assert.AreEqual(1L, rows[0]["Id"], "Unexpected Id");
        Assert.AreEqual("Updated", rows[0]["Name"], "Unexpected name");

        List<string> names = await propertyBags
            .OrderBy(e => EF.Property<long>(e, "Id"))
            .Select(e => EF.Property<string>(e, "Name"))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Assert.AreEqual("Updated,Other", string.Join(",", names), "Unexpected rows in the table");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync on an entity with an owned type.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>EF Core can't read an owned type from the updated rows, so it must throw before anything is updated.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"OwnedType {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"OwnedType {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_OwnedType_ThrowsNotSupportedException(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.AddCustomer(modelBuilder, owned: true))
            .ConfigureAwait(false);

        context.Add(new Customer { Name = "Fred", Address = new Address { City = "Paris" } });
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT / ASSERT
        NotSupportedException exception = await Assert.ThrowsExactlyAsync<NotSupportedException>(
            () => context.Set<Customer>().ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.Name, "Bob"), cancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.AreEqual("ExecuteUpdateGetRowsAsync does not support entity types with owned types (Customer.Address).", exception.Message, "Unexpected exception message");
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        string name = await context.Set<Customer>().Select(e => e.Name).SingleAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual("Fred", name, "The row has been updated");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync on an entity type in an inheritance hierarchy mapped with TPT or TPC.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="tablePerConcreteType"><see langword="true"/> for TPC, <see langword="false"/> for TPT.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>EF Core can't read the updated rows of a hierarchy without a discriminator, so it must throw before anything is updated.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.Sqlite} TPT")]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.Sqlite} TPC")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.SqlServer} TPT")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.SqlServer} TPC")]
    public async Task ExecuteUpdateGetRowsAsync_TptOrTpcInheritance_ThrowsNotSupportedException(string databaseType, bool tablePerConcreteType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.AddAnimals(modelBuilder, tablePerConcreteType))
            .ConfigureAwait(false);

        context.Add(new Dog { Name = "Rex", Breed = "Collie" });
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT / ASSERT
        NotSupportedException exception = await Assert.ThrowsExactlyAsync<NotSupportedException>(
            () => context.Set<Dog>().ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.Breed, "Spaniel"), cancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.AreEqual("ExecuteUpdateGetRowsAsync does not support entity types in an inheritance hierarchy mapped with TPT or TPC (Animal).", exception.Message, "Unexpected exception message");
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        string? breed = await context.Set<Dog>().Select(e => e.Breed).SingleAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual("Collie", breed, "The row has been updated");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync on an entity with a complex type.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>A complex type is stored in the entity's own columns, so it's read from the updated rows.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"ComplexType {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"ComplexType {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_ComplexType_ReturnsUpdatedRows(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.AddCustomer(modelBuilder, owned: false))
            .ConfigureAwait(false);

        context.Add(new Customer { Name = "Fred", Address = new Address { City = "Paris" } });
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT
        IList<Customer> rows = await context.Set<Customer>()
            .ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.Address.City, "London"), cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.HasCount(1, rows, "Invalid count");
        Assert.AreEqual("Fred", rows[0].Name, "Unexpected name");
        Assert.AreEqual("London", rows[0].Address.City, "Unexpected city");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync on an entity type with a navigation the model includes automatically (<c>AutoInclude</c>).
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Including it would join the related rows to the updated rows, which EF Core can't do to a statement with RETURNING / OUTPUT, so it's
    /// left out and the returned row's children aren't loaded.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"AutoIncludedNavigation {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"AutoIncludedNavigation {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_AutoIncludedNavigation_ReturnsUpdatedRowsWithoutRelatedEntities(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddAutoIncludedNavigation)
            .ConfigureAwait(false);

        NavigationParent parent = new() { Name = "Parent" };
        parent.Children.Add(new NavigationChild { Name = "Child" });
        context.Add(parent);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();

        // ACT
        IList<NavigationParent> rows = await context.Set<NavigationParent>()
            .ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.Name, "Renamed"), cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.HasCount(1, rows, "Invalid count");
        Assert.AreEqual("Renamed", rows[0].Name, "Unexpected name");
        Assert.IsEmpty(rows[0].Children, "The related entities were loaded");

        NavigationParent stored = await context.Set<NavigationParent>().AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual("Renamed", stored.Name, "The row wasn't updated");
        Assert.HasCount(1, stored.Children, "The child wasn't kept");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync with a Where through a navigation.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The Where reads the parent's table, so the update reads two tables (SQLite updates with UPDATE ... FROM, SQL Server with a join). Only the
    /// matching child rows must be updated and returned. The SQL is checked by logging the commands that are run.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"WhereThroughNavigation {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"WhereThroughNavigation {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_WhereThroughNavigation_UpdatesAndReturnsMatchingRows(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;
        List<string> log = [];

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder =>
            {
                optionsBuilder.UseExecuteUpdateExtensions();
                optionsBuilder.LogTo(log.Add, [RelationalEventId.CommandExecuted], LogLevel.Information);
            },
            customModelCreationActions: modelBuilder =>
            {
                modelBuilder.Entity<NavigationParent>();
                modelBuilder.Entity<NavigationChild>();
            })
            .ConfigureAwait(false);

        NavigationParent parent = new() { Name = "Parent" };
        parent.Children.Add(new NavigationChild { Name = "Child 1" });
        parent.Children.Add(new NavigationChild { Name = "Child 2" });

        NavigationParent other = new() { Name = "Other" };
        other.Children.Add(new NavigationChild { Name = "Other child" });

        context.AddRange(parent, other);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        context.ChangeTracker.Clear();
        log.Clear();

        // ACT
        IList<NavigationChild> rows = await context.Set<NavigationChild>()
            .Where(e => e.Parent.Name == "Parent")
            .ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.Name, e => e.Name + " Updated"), cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.Contains(nameof(NavigationParent), string.Join(Environment.NewLine, log), "The parent's table is not in the SQL");
        Assert.AreEqual("Child 1 Updated,Child 2 Updated", string.Join(",", rows.Select(r => r.Name).Order(StringComparer.Ordinal)), "Unexpected rows returned");

        List<string> names = await context.Set<NavigationChild>()
            .Select(e => e.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Assert.AreEqual("Child 1 Updated,Child 2 Updated,Other child", string.Join(",", names.Order(StringComparer.Ordinal)), "Unexpected rows in the table");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync on SQLite waits for another connection that is reading the database.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Outside a transaction, SQLite commits an UPDATE ... RETURNING as its last row is read, and Microsoft.Data.Sqlite doesn't wait for the
    /// reader to finish then, so the call would fail at once with "database is locked".
    /// </remarks>
    [TestMethod]
    public async Task ExecuteUpdateGetRowsAsync_SqliteWhileAnotherConnectionReads_WaitsAndUpdatesRows()
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.Sqlite,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string updatedValue = "Updated TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, "Original TestValue", 3, this._testContext.CancellationToken).ConfigureAwait(false);

        Task readLockReleased = ExecuteUpdateTestUtils.HoldSqliteReadLock(this._testContext, TimeSpan.FromSeconds(1));

        // ACT
        IList<TestTable1> rows = await context.TestTable1
            .ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.TestField, updatedValue), this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        await readLockReleased.ConfigureAwait(false);

        ExecuteUpdateTestUtils.AssertStateCleared(context);

        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");
        Assert.HasCount(3, rows, "Unexpected count");

        List<TestTable1> storedRows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.IsTrue(storedRows.All(r => r.TestField == updatedValue), "The rows have not been updated in the table");
    }

    /// <summary>
    /// Test ExecuteUpdateGetRowsAsync cancelled after the update has run, but before its rows have been read, updates nothing.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Outside a transaction, SQL Server commits the update before its rows are returned, so the rows would be updated without being returned.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"CancelledBeforeRowsRead {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"CancelledBeforeRowsRead {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpdateGetRowsAsync_CancelledBeforeRowsRead_UpdatesNothing(string databaseType)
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

        string originalValue = "Original TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 3, this._testContext.CancellationToken).ConfigureAwait(false);

        using CancellationTokenSource cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(this._testContext.CancellationToken);
        interceptor.CancelAfterNextReader(cancellationTokenSource);

        // ACT / ASSERT
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => context.TestTable1.ExecuteUpdateGetRowsAsync(builder => builder.SetProperty(e => e.TestField, "Updated TestValue"), cancellationTokenSource.Token),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.IsTrue(interceptor.HasCancelled, "The token was not cancelled");
        ExecuteUpdateTestUtils.AssertStateCleared(context);
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<TestTable1> storedRows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(3, storedRows, "Unexpected count");
        Assert.IsTrue(storedRows.All(r => r.TestField == originalValue), "The rows have been updated in the table");
    }

    #endregion ExecuteUpdateGetRowsAsync tests
}
