// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using DotDoc.EntityFrameworkCore.Extensions.ExecuteUpdate;
using DotDoc.EntityFrameworkCore.Extensions.TableHints;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Data;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Execute;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model.ExecuteUpdate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using System.Data.Common;
using System.Linq.Expressions;
using System.Transactions;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.ExecuteUpdate;

/// <summary>
/// Tests for ExecuteUpsertGetCount extensions.
/// </summary>
[TestClass]
public class ExecuteUpsertGetCountTests
{
    #region private fields

    /// <summary>
    /// The MSTest <see cref="TestContext"/> for the current test.
    /// </summary>
    private readonly TestContext _testContext;

    #endregion private fields

    #region public constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ExecuteUpsertGetCountTests"/> class.
    /// </summary>
    /// <param name="testContext">The MSTest test context.</param>
    public ExecuteUpsertGetCountTests(TestContext testContext)
    {
        this._testContext = testContext;
    }

    #endregion public constructors

    #region ExecuteUpsertGetCountAsync tests

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync with Null IQueryable source parameter.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task ExecuteUpsertGetCountAsync_NullSource_ThrowsArgumentNullException()
    {
        // ARRANGE
        IQueryable<TestTable1> source = null!;
        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => { });

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => source.ExecuteUpsertGetCountAsync(setPropertyCalls, cancellationToken: this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync with Null UpdateSettersBuilder setPropertyCalls parameter.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task ExecuteUpsertGetCountAsync_NullSetPropertyCalls_ThrowsArgumentNullException()
    {
        // ARRANGE
        IQueryable<TestTable1> source = Array.Empty<TestTable1>().AsQueryable();
        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = null!;

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => source.ExecuteUpsertGetCountAsync(setPropertyCalls, cancellationToken: this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync with a query that is not an EF Core query.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task ExecuteUpsertGetCountAsync_NonEfCoreSource_ThrowsArgumentException()
    {
        // ARRANGE
        IQueryable<TestTable1> source = Array.Empty<TestTable1>().AsQueryable();
        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, "Updated TestValue"));

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => source.ExecuteUpsertGetCountAsync(setPropertyCalls, cancellationToken: this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync updating records with update parameters only.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="count">Number of records to upsert.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, 1, DisplayName = $"ExistingRowsUpdateSettersOnly {DatabaseTypes.Sqlite} Update 1 record")]
    [DataRow(DatabaseTypes.Sqlite, 10, DisplayName = $"ExistingRowsUpdateSettersOnly {DatabaseTypes.Sqlite} Update 10 records")]
    [DataRow(DatabaseTypes.SqlServer, 1, DisplayName = $"ExistingRowsUpdateSettersOnly {DatabaseTypes.SqlServer} Update 1 record")]
    [DataRow(DatabaseTypes.SqlServer, 10, DisplayName = $"ExistingRowsUpdateSettersOnly {DatabaseTypes.SqlServer} Update 10 records")]
    public async Task ExecuteUpsertGetCountAsync_ExistingRowsUpdateSettersOnly_UpdatesRows(string databaseType, int count)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string originalValue = "Original TestValue";
        string updatedValue = "Updated TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, (count + 1) * 10, this._testContext.CancellationToken).ConfigureAwait(false);

        long startId = 2;
        long endId = startId + count;

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id >= startId && e.Id < endId);

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, updatedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(count, upsertRowCount, "Invalid count");

        IList<TestTable1> rows = await source
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        foreach (TestTable1 row in rows)
        {
            Assert.AreEqual(updatedValue, row.TestField, "Unexpected field value");
        }
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync updating records with update and insert parameters.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="count">Number of records to upsert.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, 1, DisplayName = $"ExistingRowsUpdateAndInsertSetters {DatabaseTypes.Sqlite} Update 1 record")]
    [DataRow(DatabaseTypes.Sqlite, 10, DisplayName = $"ExistingRowsUpdateAndInsertSetters {DatabaseTypes.Sqlite} Update 10 records")]
    [DataRow(DatabaseTypes.SqlServer, 1, DisplayName = $"ExistingRowsUpdateAndInsertSetters {DatabaseTypes.SqlServer} Update 1 record")]
    [DataRow(DatabaseTypes.SqlServer, 10, DisplayName = $"ExistingRowsUpdateAndInsertSetters {DatabaseTypes.SqlServer} Update 10 records")]
    public async Task ExecuteUpsertGetCountAsync_ExistingRowsUpdateAndInsertSetters_UpdatesRows(string databaseType, int count)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string originalValue = "Original TestValue";
        string updatedValue = "Updated TestValue";
        string insertedValue = "Inserted TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, (count + 1) * 10, this._testContext.CancellationToken).ConfigureAwait(false);

        long startId = 2;
        long endId = startId + count;

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id >= startId && e.Id < endId);

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, updatedValue);
            },
            insertSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, insertedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(count, upsertRowCount, "Invalid count");

        IList<TestTable1> rows = await source
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        foreach (TestTable1 row in rows)
        {
            Assert.AreEqual(updatedValue, row.TestField, "Unexpected field value");
        }
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync inserting a record with update parameters only.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"NoRowUpdateSettersOnly {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"NoRowUpdateSettersOnly {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpsertGetCountAsync_NoRowUpdateSettersOnly_InsertsRow(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        int count = 1;

        string insertedValue = "Inserted TestValue";

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == -1);

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, insertedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(count, upsertRowCount, "Invalid count");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(count, rows, "Unexpected count");
        Assert.AreEqual(insertedValue, rows[0].TestField, "Unexpected field value");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync inserting a record with update and insert parameters.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"NoRowUpdateAndInsertSetters {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"NoRowUpdateAndInsertSetters {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpsertGetCountAsync_NoRowUpdateAndInsertSetters_InsertsRow(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        int count = 1;

        string updatedValue = "Updated TestValue";
        string insertedValue = "Inserted TestValue";

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == -1);

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, updatedValue);
            },
            insertSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, insertedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(count, upsertRowCount, "Invalid count");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(count, rows, "Unexpected count");
        Assert.AreEqual(insertedValue, rows[0].TestField, "Unexpected field value");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync enlists in a transaction already started by the caller.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"ExistingTransaction {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"ExistingTransaction {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpsertGetCountAsync_ExistingTransaction_EnlistsInIt(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string insertedValue = "Inserted TestValue";

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == -1);

        // ACT
        int upsertRowCount;
        await using (IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(this._testContext.CancellationToken).ConfigureAwait(false))
        {
            upsertRowCount = await source.ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder =>
                {
                    builder.SetProperty(e => e.TestField, insertedValue);
                },
                cancellationToken: this._testContext.CancellationToken)
                .ConfigureAwait(false);

            Assert.AreSame(transaction, context.Database.CurrentTransaction, "Caller transaction should still be current");

            await transaction.RollbackAsync(this._testContext.CancellationToken).ConfigureAwait(false);
        }

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.IsEmpty(rows, "Insert should have been rolled back with the caller transaction");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync passes on the database exception and disposes its transaction when the insert fails.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>No rows match the update, so a row is inserted, which breaks the unique index on <see cref="TestTable2.TestField"/>.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"InsertFails {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"InsertFails {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpsertGetCountAsync_InsertFails_ThrowsDbException(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string value = "TestValue";

        context.Add(new TestTable2 { TestField = value });
        await context.SaveChangesAsync(this._testContext.CancellationToken).ConfigureAwait(false);

        IQueryable<TestTable2> source = context.TestTable2.Where(e => e.Id == -1);

        // ACT / ASSERT
        await Assert.ThrowsAsync<DbException>(
            () => source.ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder =>
                {
                    builder.SetProperty(e => e.TestField, value);
                },
                cancellationToken: this._testContext.CancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.IsNull(context.Database.CurrentTransaction, "The upsert transaction has not been disposed");

        List<TestTable2> rows = await context.TestTable2
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected count");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync with a database provider that is not relational.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Uses the EF Core in-memory provider, which is not relational.</remarks>
    [TestMethod]
    public async Task ExecuteUpsertGetCountAsync_NonRelationalProvider_ThrowsInvalidOperationException()
    {
        // ARRANGE
        DbContextOptions<PooledContext> options = new DbContextOptionsBuilder<PooledContext>()
            .UseInMemoryDatabase(nameof(this.ExecuteUpsertGetCountAsync_NonRelationalProvider_ThrowsInvalidOperationException))
            .Options;

        using PooledContext context = new(options);

        Action<UpdateSettersBuilder<TestTable1>> setPropertyCalls = new(builder => builder.SetProperty(e => e.TestField, "Updated TestValue"));

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => context.TestTable1.ExecuteUpsertGetCountAsync(setPropertyCalls, cancellationToken: this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);

        Assert.Contains("is not a relational provider", exception.Message, "Unexpected exception message");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync without UseExecuteUpdateExtensions.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Without the extensions the update step would run before the insert step failed, so it must throw before anything is updated.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"NoUseExecuteUpdateExtensions {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"NoUseExecuteUpdateExtensions {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpsertGetCountAsync_NoUseExecuteUpdateExtensions_ThrowsInvalidOperationException(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, databaseType).ConfigureAwait(false);

        string originalValue = "Original TestValue";
        string updatedValue = "Updated TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 5, this._testContext.CancellationToken).ConfigureAwait(false);

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id <= 2);

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => source.ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder =>
                {
                    builder.SetProperty(e => e.TestField, updatedValue);
                },
                cancellationToken: this._testContext.CancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.Contains(nameof(ExecuteUpdateExtensions.UseExecuteUpdateExtensions), exception.Message, "Unexpected exception message");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(5, rows, "Unexpected count");
        Assert.IsTrue(rows.All(r => r.TestField == originalValue), "Rows have been updated");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync inserts a record on SQL Server when the session has SET NOCOUNT ON.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The upsert inserts when the update count is 0. If the SET NOCOUNT OFF that EF Core writes before a SQL Server UPDATE is lost,
    /// the update count is -1, so nothing is inserted and -1 is returned.
    /// </remarks>
    [TestMethod]
    public async Task ExecuteUpsertGetCountAsync_SqlServerNoCountOn_InsertsRowAndReturnsCount()
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.SqlServer,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string insertedValue = "Inserted TestValue";

        await context.Database.OpenConnectionAsync(this._testContext.CancellationToken).ConfigureAwait(false);
        await context.Database.ExecuteSqlRawAsync("SET NOCOUNT ON", this._testContext.CancellationToken).ConfigureAwait(false);

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == -1);

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, insertedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected count");
        Assert.AreEqual(insertedValue, rows[0].TestField, "Unexpected field value");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync with table hints on SQL Server.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>The upsert adds its own lock hints, so it must throw before a transaction is started or anything is updated.</remarks>
    [TestMethod]
    public async Task ExecuteUpsertGetCountAsync_SqlServerTableHints_ThrowsNotSupportedException()
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.SqlServer,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string originalValue = "Original TestValue";
        string updatedValue = "Updated TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 5, this._testContext.CancellationToken).ConfigureAwait(false);

        IQueryable<TestTable1> source = context.TestTable1
            .WithTableHints(tableHints => tableHints.For<TestTable1>(SqlServerTableHints.RowLock))
            .Where(e => e.Id <= 2);

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<NotSupportedException>(
            () => source.ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder =>
                {
                    builder.SetProperty(e => e.TestField, updatedValue);
                },
                cancellationToken: this._testContext.CancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(5, rows, "Unexpected count");
        Assert.IsTrue(rows.All(r => r.TestField == originalValue), "Rows have been updated");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync adds the lock hints to the update on SQL Server.
    /// </summary>
    /// <param name="rowExists">If true the row exists so it is updated, else it is inserted.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// UPDLOCK and HOLDLOCK stop two upserts running at the same time from both inserting. Only the update needs them.
    /// The SQL is checked by logging the commands that are run.
    /// </remarks>
    [TestMethod]
    [DataRow(true, DisplayName = "SqlServerUpsert Update")]
    [DataRow(false, DisplayName = "SqlServerUpsert Insert")]
    public async Task ExecuteUpsertGetCountAsync_SqlServerUpsert_AddsLockHintsToUpdate(bool rowExists)
    {
        // ARRANGE
        List<string> log = [];

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.SqlServer,
            customConfigurationActions: optionsBuilder =>
            {
                optionsBuilder.UseExecuteUpdateExtensions();
                optionsBuilder.LogTo(log.Add, [RelationalEventId.CommandExecuted], LogLevel.Information);
            })
            .ConfigureAwait(false);

        await DatabaseUtils.CreateTestTableEntriesAsync(context, "Original TestValue", 5, this._testContext.CancellationToken).ConfigureAwait(false);

        string lockHints = $"WITH ({SqlServerTableHints.HoldLock}, {SqlServerTableHints.UpdLock})";
        string upsertedValue = "Upserted TestValue";
        long id = rowExists ? 1 : -1;

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == id);

        log.Clear();

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, upsertedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");

        string? updateSql = log.FirstOrDefault(l => l.Contains("UPDATE", StringComparison.Ordinal));
        string? insertSql = log.FirstOrDefault(l => l.Contains("INSERT", StringComparison.Ordinal));

        Assert.IsNotNull(updateSql, "The update was not run");
        Assert.Contains(lockHints, updateSql, "Lock hints missing from the update");

        if (rowExists)
        {
            Assert.IsNull(insertSql, "The insert should not have been run");
        }
        else
        {
            Assert.IsNotNull(insertSql, "The insert was not run");
            Assert.DoesNotContain(lockHints, insertSql, "Lock hints should not be on the insert");
        }
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync with table hints on SQLite.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Table hints are SQL Server only and <c>WithTableHints</c> does nothing on SQLite, so the upsert runs as normal.</remarks>
    [TestMethod]
    public async Task ExecuteUpsertGetCountAsync_SqliteTableHints_IgnoresHints()
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.Sqlite,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string updatedValue = "Updated TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, "Original TestValue", 5, this._testContext.CancellationToken).ConfigureAwait(false);

        IQueryable<TestTable1> source = context.TestTable1
            .WithTableHints(tableHints => tableHints.For<TestTable1>(SqlServerTableHints.RowLock))
            .Where(e => e.Id <= 2);

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, updatedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(2, upsertRowCount, "Invalid count");

        List<TestTable1> rows = await context.TestTable1
            .Where(e => e.Id <= 2)
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(2, rows, "Unexpected count");
        Assert.IsTrue(rows.All(r => r.TestField == updatedValue), "Rows have not been updated");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync with table hints and a method call in the Where clause on SQL Server.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The table hints must still be found when the Where lambda contains a method call (<c>Contains</c>), which is visited after the
    /// table hints tag. If they were missed, the upsert would add its own hints and the query would fail with a different exception.
    /// </remarks>
    [TestMethod]
    public async Task ExecuteUpsertGetCountAsync_SqlServerTableHintsAndMethodCall_ThrowsNotSupportedException()
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.SqlServer,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string originalValue = "Original TestValue";
        string updatedValue = "Updated TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 5, this._testContext.CancellationToken).ConfigureAwait(false);

        IQueryable<TestTable1> source = context.TestTable1
            .WithTableHints(tableHints => tableHints.For<TestTable1>(SqlServerTableHints.RowLock))
            .Where(e => e.TestField.Contains("Original"));

        // ACT / ASSERT
        NotSupportedException exception = await Assert.ThrowsExactlyAsync<NotSupportedException>(
            () => source.ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder =>
                {
                    builder.SetProperty(e => e.TestField, updatedValue);
                },
                cancellationToken: this._testContext.CancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.Contains(nameof(ExecuteUpdateExtensions.ExecuteUpsertGetCountAsync), exception.Message, "Unexpected exception message");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(5, rows, "Unexpected count");
        Assert.IsTrue(rows.All(r => r.TestField == originalValue), "Rows have been updated");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync with a retrying execution strategy.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="rowExists">If true the row exists so it is updated, else it is inserted.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// A retrying execution strategy (e.g. <c>EnableRetryOnFailure</c>) throws if a transaction is begun outside it, so the upsert must begin
    /// its transaction inside the context's execution strategy.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"RetryingExecutionStrategy {DatabaseTypes.Sqlite} Update")]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"RetryingExecutionStrategy {DatabaseTypes.Sqlite} Insert")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"RetryingExecutionStrategy {DatabaseTypes.SqlServer} Update")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"RetryingExecutionStrategy {DatabaseTypes.SqlServer} Insert")]
    public async Task ExecuteUpsertGetCountAsync_RetryingExecutionStrategy_UpsertsRow(string databaseType, bool rowExists)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder
                .UseExecuteUpdateExtensions()
                .ReplaceService<IExecutionStrategyFactory, RetryOnceExecutionStrategyFactory>())
            .ConfigureAwait(false);

        string originalValue = "Original TestValue";
        string upsertedValue = "Upserted TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 5, this._testContext.CancellationToken).ConfigureAwait(false);

        long id = rowExists ? 1 : -1;

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == id);

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, upsertedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(rowExists ? 5 : 6, rows, "Unexpected count");
        Assert.HasCount(1, rows.Where(r => r.TestField == upsertedValue), "Unexpected number of upserted rows");

        if (rowExists)
        {
            Assert.AreEqual(upsertedValue, rows.Single(r => r.Id == 1).TestField, "The row has not been updated");
        }
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync is run again in a new transaction when its commit fails with a transient error.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="rowExists">If true the row exists so it is updated, else it is inserted.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The first attempt's transaction must be rolled back before the upsert is run again, so the update (which appends to the current value)
    /// is applied once and the insert gives one row.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"CommitFails {DatabaseTypes.Sqlite} Update")]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"CommitFails {DatabaseTypes.Sqlite} Insert")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"CommitFails {DatabaseTypes.SqlServer} Update")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"CommitFails {DatabaseTypes.SqlServer} Insert")]
    public async Task ExecuteUpsertGetCountAsync_CommitFails_RetriesInNewTransaction(string databaseType, bool rowExists)
    {
        // ARRANGE
        CommitFailingTransactionInterceptor interceptor = new();

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder
                .UseExecuteUpdateExtensions()
                .AddInterceptors(interceptor)
                .ReplaceService<IExecutionStrategyFactory, RetryOnceExecutionStrategyFactory>())
            .ConfigureAwait(false);

        string originalValue = "Original TestValue";
        string insertedValue = "Inserted TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 5, this._testContext.CancellationToken).ConfigureAwait(false);

        long id = rowExists ? 1 : -1;

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == id);

        interceptor.CommitFailuresToThrow = 1;

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, e => e.TestField + " Updated");
            },
            insertSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, insertedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(0, interceptor.CommitFailuresToThrow, "The simulated transient error wasn't thrown");
        Assert.AreEqual(1, upsertRowCount, "Invalid count");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        if (rowExists)
        {
            Assert.HasCount(5, rows, "Unexpected count");
            Assert.AreEqual($"{originalValue} Updated", rows.Single(r => r.Id == 1).TestField, "The row should have been updated once");
        }
        else
        {
            Assert.HasCount(6, rows, "Unexpected count");
            Assert.HasCount(1, rows.Where(r => r.TestField == insertedValue), "One row should have been inserted");
        }
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync runs in a System.Transactions transaction on SQL Server.
    /// </summary>
    /// <param name="enlist">If true the connection is enlisted in the transaction with EnlistTransaction, else the transaction is an ambient one (TransactionScope).</param>
    /// <param name="commit">If true the transaction is committed, else it is rolled back.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Neither kind of transaction sets <c>CurrentTransaction</c>, but EF Core won't begin a new transaction while the connection is in one,
    /// so the upsert must run in it. EF Core's SQLite provider doesn't support System.Transactions, so this is SQL Server only.
    /// </remarks>
    [TestMethod]
    [DataRow(false, true, DisplayName = "SqlServerSystemTransaction TransactionScope Commit")]
    [DataRow(false, false, DisplayName = "SqlServerSystemTransaction TransactionScope Rollback")]
    [DataRow(true, true, DisplayName = "SqlServerSystemTransaction EnlistTransaction Commit")]
    [DataRow(true, false, DisplayName = "SqlServerSystemTransaction EnlistTransaction Rollback")]
    public async Task ExecuteUpsertGetCountAsync_SqlServerSystemTransaction_RunsInIt(bool enlist, bool commit)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.SqlServer,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string insertedValue = "Inserted TestValue";

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == -1);

        // ACT
        int upsertRowCount;

        if (enlist)
        {
            using CommittableTransaction transaction = new();

            await context.Database.OpenConnectionAsync(this._testContext.CancellationToken).ConfigureAwait(false);
            context.Database.EnlistTransaction(transaction);

            upsertRowCount = await source.ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder =>
                {
                    builder.SetProperty(e => e.TestField, insertedValue);
                },
                cancellationToken: this._testContext.CancellationToken)
                .ConfigureAwait(false);

            if (commit)
            {
                transaction.Commit();
            }
            else
            {
                transaction.Rollback();
            }

            await context.Database.CloseConnectionAsync().ConfigureAwait(false);
        }
        else
        {
            using TransactionScope scope = new(TransactionScopeAsyncFlowOption.Enabled);

            upsertRowCount = await source.ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder =>
                {
                    builder.SetProperty(e => e.TestField, insertedValue);
                },
                cancellationToken: this._testContext.CancellationToken)
                .ConfigureAwait(false);

            if (commit)
            {
                scope.Complete();
            }
        }

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");
        Assert.IsNull(context.Database.CurrentTransaction, "The upsert has begun its own transaction");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(commit ? 1 : 0, rows, commit ? "The insert should have been committed with the transaction" : "The insert should have been rolled back with the transaction");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync inserting a record when the query has chained Where calls.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="whereCount">The number of chained Where calls.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Every Where must be removed from the query for the insert, not just the last one, otherwise the insert throws.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, 2, DisplayName = $"ChainedWhere {DatabaseTypes.Sqlite} 2 Where calls")]
    [DataRow(DatabaseTypes.Sqlite, 3, DisplayName = $"ChainedWhere {DatabaseTypes.Sqlite} 3 Where calls")]
    [DataRow(DatabaseTypes.SqlServer, 2, DisplayName = $"ChainedWhere {DatabaseTypes.SqlServer} 2 Where calls")]
    [DataRow(DatabaseTypes.SqlServer, 3, DisplayName = $"ChainedWhere {DatabaseTypes.SqlServer} 3 Where calls")]
    public async Task ExecuteUpsertGetCountAsync_ChainedWhere_InsertsRow(string databaseType, int whereCount)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        string originalValue = "Original TestValue";
        string insertedValue = "Inserted TestValue";

        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 5, this._testContext.CancellationToken).ConfigureAwait(false);

        // No row matches the first Where, so the upsert inserts a row.
        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == -1);

        for (int i = 1; i < whereCount; i++)
        {
            source = source.Where(e => e.TestField != insertedValue);
        }

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, insertedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");

        List<TestTable1> rows = await context.TestTable1
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.HasCount(6, rows, "Unexpected count");
        Assert.HasCount(1, rows.Where(r => r.TestField == insertedValue), "One row should have been inserted");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync on an entity type with a global query filter.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="row">Which row the query is for: "Visible" (a row the filter lets through), "Missing" (no row) or "Hidden" (a row the filter hides).</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The update keeps the filter, so it only updates rows the filter lets through, and the insert ignores it, as an insert can't have a Where.
    /// So a hidden row is left alone and a new row is inserted.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, "Visible", DisplayName = $"GlobalQueryFilter {DatabaseTypes.Sqlite} Visible row is updated")]
    [DataRow(DatabaseTypes.Sqlite, "Missing", DisplayName = $"GlobalQueryFilter {DatabaseTypes.Sqlite} Missing row is inserted")]
    [DataRow(DatabaseTypes.Sqlite, "Hidden", DisplayName = $"GlobalQueryFilter {DatabaseTypes.Sqlite} Hidden row is left alone and a row is inserted")]
    [DataRow(DatabaseTypes.SqlServer, "Visible", DisplayName = $"GlobalQueryFilter {DatabaseTypes.SqlServer} Visible row is updated")]
    [DataRow(DatabaseTypes.SqlServer, "Missing", DisplayName = $"GlobalQueryFilter {DatabaseTypes.SqlServer} Missing row is inserted")]
    [DataRow(DatabaseTypes.SqlServer, "Hidden", DisplayName = $"GlobalQueryFilter {DatabaseTypes.SqlServer} Hidden row is left alone and a row is inserted")]
    public async Task ExecuteUpsertGetCountAsync_GlobalQueryFilter_UpdatesOnlyVisibleRows(string databaseType, string row)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => modelBuilder.Entity<TestTable1>().HasQueryFilter(e => e.TestField != "Hidden TestValue"))
            .ConfigureAwait(false);

        string originalValue = "Original TestValue";
        string hiddenValue = "Hidden TestValue";
        string upsertedValue = "Upserted TestValue";

        // Rows 1 and 2 are visible, row 3 is hidden by the filter.
        await DatabaseUtils.CreateTestTableEntriesAsync(context, originalValue, 2, this._testContext.CancellationToken).ConfigureAwait(false);
        await DatabaseUtils.CreateTestTableEntriesAsync(context, hiddenValue, 1, this._testContext.CancellationToken).ConfigureAwait(false);

        long id = row switch
        {
            "Visible" => 1,
            "Hidden" => 3,
            _ => -1,
        };

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == id);

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, upsertedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");

        List<TestTable1> rows = await context.TestTable1
            .IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(this._testContext.CancellationToken)
            .ConfigureAwait(false);

        Assert.AreEqual(hiddenValue, rows.Single(r => r.Id == 3).TestField, "The hidden row should have been left alone");
        Assert.HasCount(1, rows.Where(r => r.TestField == upsertedValue), "Unexpected number of upserted rows");

        if (row == "Visible")
        {
            Assert.HasCount(3, rows, "Unexpected count");
            Assert.AreEqual(upsertedValue, rows.Single(r => r.Id == 1).TestField, "The row has not been updated");
        }
        else
        {
            Assert.HasCount(4, rows, "A row should have been inserted");
        }
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync only adds the lock hints to the table being upserted on SQL Server, not to a table in a subquery.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Locking the subquery's table as well would hold more locks than the upsert needs until the transaction ends.
    /// The SQL is checked by logging the commands that are run.
    /// </remarks>
    [TestMethod]
    public async Task ExecuteUpsertGetCountAsync_SqlServerSubquery_AddsLockHintsOnlyToUpsertedTable()
    {
        // ARRANGE
        List<string> log = [];

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            DatabaseTypes.SqlServer,
            customConfigurationActions: optionsBuilder =>
            {
                optionsBuilder.UseExecuteUpdateExtensions();
                optionsBuilder.LogTo(log.Add, [RelationalEventId.CommandExecuted], LogLevel.Information);
            })
            .ConfigureAwait(false);

        await DatabaseUtils.CreateTestTableEntriesAsync(context, "Original TestValue", 5, this._testContext.CancellationToken).ConfigureAwait(false);

        string lockHints = $"WITH ({SqlServerTableHints.HoldLock}, {SqlServerTableHints.UpdLock})";
        string upsertedValue = "Upserted TestValue";

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == 1 && !context.TestTable2.Any(t2 => t2.TestField == e.TestField));

        log.Clear();

        // ACT
        int upsertRowCount = await source.ExecuteUpsertGetCountAsync(
            updateSetPropertyCalls: builder =>
            {
                builder.SetProperty(e => e.TestField, upsertedValue);
            },
            cancellationToken: this._testContext.CancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");

        string? updateSql = log.FirstOrDefault(l => l.Contains("UPDATE", StringComparison.Ordinal));

        Assert.IsNotNull(updateSql, "The update was not run");
        Assert.Contains("[TestTable2RealName]", updateSql, "The subquery is missing from the update");
        Assert.AreEqual(1, updateSql.Split(lockHints).Length - 1, "The lock hints should only be on the table being upserted");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync on a derived type of a table-per-hierarchy inheritance hierarchy.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="rowExists">If true the row exists so it is updated, else it is inserted.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The insert must allow EF Core's filter on the discriminator, which is still there after the Where is removed, and write the discriminator,
    /// which the setters don't set.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"TphDerivedType {DatabaseTypes.Sqlite} Update")]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"TphDerivedType {DatabaseTypes.Sqlite} Insert")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"TphDerivedType {DatabaseTypes.SqlServer} Update")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"TphDerivedType {DatabaseTypes.SqlServer} Insert")]
    public async Task ExecuteUpsertGetCountAsync_TphDerivedType_UpsertsRow(string databaseType, bool rowExists)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddMappedEntities)
            .ConfigureAwait(false);

        if (rowExists)
        {
            context.Add(new Dog { Name = "Rex", Breed = "Collie" });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            context.ChangeTracker.Clear();
        }

        // ACT
        int upsertRowCount = await context.Set<Dog>()
            .Where(e => e.Name == "Rex")
            .ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder => builder.SetProperty(e => e.Breed, "Spaniel"),
                insertSetPropertyCalls: builder => builder
                    .SetProperty(e => e.Name, "Rex")
                    .SetProperty(e => e.Breed, "Spaniel"),
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<Animal> rows = await context.Set<Animal>().AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected count");
        Dog? dog = rows[0] as Dog;
        Assert.IsNotNull(dog, "The row was not read back as a Dog");
        Assert.AreEqual("Spaniel", dog.Breed, "Unexpected breed");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync on an abstract entity type, with and without a row that matches.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="rowExists">If true a row matches, so the upsert would only need to update it.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// A row of an abstract type can't be inserted, so the upsert must throw before anything is run, even when a row matches,
    /// so that the result doesn't depend on the data.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"AbstractType {DatabaseTypes.Sqlite} Row exists")]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"AbstractType {DatabaseTypes.Sqlite} No row")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"AbstractType {DatabaseTypes.SqlServer} Row exists")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"AbstractType {DatabaseTypes.SqlServer} No row")]
    public async Task ExecuteUpsertGetCountAsync_AbstractType_ThrowsInvalidOperationException(string databaseType, bool rowExists)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddVehicles)
            .ConfigureAwait(false);

        if (rowExists)
        {
            context.Add(new Car { Name = "Van", Doors = 3 });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            context.ChangeTracker.Clear();
        }

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => context.Set<Vehicle>()
                .Where(e => e.Name == "Van")
                .ExecuteUpsertGetCountAsync(builder => builder.SetProperty(e => e.Name, "Lorry"), cancellationToken: cancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.AreEqual("ExecuteUpsertGetCountAsync can't insert a row of Vehicle, as it's an abstract type.", exception.Message, "Unexpected exception message");

        List<Vehicle> rows = await context.Set<Vehicle>().AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

        Assert.HasCount(rowExists ? 1 : 0, rows, "Unexpected count");
        Assert.IsTrue(rows.All(r => r.Name == "Van"), "The row has been updated");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync on an entity type that EF Core reads from more than one table (a type in an inheritance hierarchy mapped
    /// with TPT, or a type with derived types mapped with TPC), with and without a row that matches.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="tablePerConcreteType"><see langword="true"/> for TPC, <see langword="false"/> for TPT.</param>
    /// <param name="entityTypeName">The entity type to upsert: <see cref="Animal"/> (the base type) or <see cref="Dog"/>.</param>
    /// <param name="rowExists">If true a row matches, so the upsert would only need to update it.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The update works with TPT, but the insert can't, so the upsert must throw before anything is run, even when a row matches, so that the
    /// result doesn't depend on the data. Its message named ExecuteInsertAsync, and said the query must not have a Where.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, false, nameof(Dog), true, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.Sqlite} TPT derived type, row exists")]
    [DataRow(DatabaseTypes.Sqlite, false, nameof(Dog), false, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.Sqlite} TPT derived type, no row")]
    [DataRow(DatabaseTypes.Sqlite, false, nameof(Animal), false, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.Sqlite} TPT base type")]
    [DataRow(DatabaseTypes.Sqlite, true, nameof(Animal), false, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.Sqlite} TPC base type")]
    [DataRow(DatabaseTypes.SqlServer, false, nameof(Dog), true, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.SqlServer} TPT derived type, row exists")]
    [DataRow(DatabaseTypes.SqlServer, false, nameof(Dog), false, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.SqlServer} TPT derived type, no row")]
    [DataRow(DatabaseTypes.SqlServer, false, nameof(Animal), false, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.SqlServer} TPT base type")]
    [DataRow(DatabaseTypes.SqlServer, true, nameof(Animal), false, DisplayName = $"TptOrTpcInheritance {DatabaseTypes.SqlServer} TPC base type")]
    public async Task ExecuteUpsertGetCountAsync_TptOrTpcInheritance_ThrowsNotSupportedException(string databaseType, bool tablePerConcreteType, string entityTypeName, bool rowExists)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.AddAnimals(modelBuilder, tablePerConcreteType))
            .ConfigureAwait(false);

        if (rowExists)
        {
            context.Add(new Dog { Name = "Rex", Breed = "Collie" });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            context.ChangeTracker.Clear();
        }

        Func<Task> action = entityTypeName switch
        {
            nameof(Dog) => () => context.Set<Dog>()
                .Where(e => e.Name == "Rex")
                .ExecuteUpsertGetCountAsync(builder => builder.SetProperty(e => e.Name, "Max"), cancellationToken: cancellationToken),
            nameof(Animal) => () => context.Set<Animal>()
                .Where(e => e.Name == "Rex")
                .ExecuteUpsertGetCountAsync(builder => builder.SetProperty(e => e.Name, "Max"), cancellationToken: cancellationToken),
            _ => throw new ArgumentException($"Unknown entity type {entityTypeName}", nameof(entityTypeName))
        };

        // ACT / ASSERT
        NotSupportedException exception = await Assert.ThrowsExactlyAsync<NotSupportedException>(action, "Unexpected exception").ConfigureAwait(false);

        Assert.AreEqual(ExecuteUpdateTestUtils.GetMoreThanOneTableMessage("ExecuteUpsertGetCountAsync", entityTypeName), exception.Message, "Unexpected exception message");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<Animal> rows = await context.Set<Animal>().AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

        Assert.HasCount(rowExists ? 1 : 0, rows, "Unexpected count");
        Assert.IsTrue(rows.All(r => r.Name == "Rex"), "The row has been updated");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync on a type without derived types in an inheritance hierarchy mapped with TPC.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="rowExists">If true the row exists so it is updated, else it is inserted.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>With TPC each type has its own table with all its columns, so EF Core reads a type without derived types from one table.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"TpcLeafType {DatabaseTypes.Sqlite} Update")]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"TpcLeafType {DatabaseTypes.Sqlite} Insert")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"TpcLeafType {DatabaseTypes.SqlServer} Update")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"TpcLeafType {DatabaseTypes.SqlServer} Insert")]
    public async Task ExecuteUpsertGetCountAsync_TpcLeafType_UpsertsRow(string databaseType, bool rowExists)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.AddAnimals(modelBuilder, tablePerConcreteType: true))
            .ConfigureAwait(false);

        if (rowExists)
        {
            context.Add(new Dog { Name = "Rex", Breed = "Collie" });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            context.ChangeTracker.Clear();
        }

        // ACT
        int upsertRowCount = await context.Set<Dog>()
            .Where(e => e.Name == "Rex")
            .ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder => builder.SetProperty(e => e.Breed, "Spaniel"),
                insertSetPropertyCalls: builder => builder
                    .SetProperty(e => e.Name, "Rex")
                    .SetProperty(e => e.Breed, "Spaniel"),
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<Animal> rows = await context.Set<Animal>().AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected count");
        Dog? dog = rows[0] as Dog;
        Assert.IsNotNull(dog, "The row was not read back as a Dog");
        Assert.AreEqual("Spaniel", dog.Breed, "Unexpected breed");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync on the base type of a table-per-hierarchy inheritance hierarchy with a Where that tests for a derived type.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="typeTest">How the Where tests the type: is, as, a cast or GetType().</param>
    /// <param name="rowExists">If true a row matches, so the upsert would only need to update it.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// The insert removes the Where, so it would insert an Animal, which the update would never find, and every call would insert another
    /// row. The upsert must throw before anything is run, even when a row matches, so that the result doesn't depend on the data.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, "is", true, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.Sqlite} is, row exists")]
    [DataRow(DatabaseTypes.Sqlite, "is", false, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.Sqlite} is, no row")]
    [DataRow(DatabaseTypes.Sqlite, "as", false, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.Sqlite} as")]
    [DataRow(DatabaseTypes.Sqlite, "cast", false, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.Sqlite} cast")]
    [DataRow(DatabaseTypes.Sqlite, "GetType", false, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.Sqlite} GetType")]
    [DataRow(DatabaseTypes.SqlServer, "is", true, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.SqlServer} is, row exists")]
    [DataRow(DatabaseTypes.SqlServer, "is", false, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.SqlServer} is, no row")]
    [DataRow(DatabaseTypes.SqlServer, "as", false, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.SqlServer} as")]
    [DataRow(DatabaseTypes.SqlServer, "cast", false, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.SqlServer} cast")]
    [DataRow(DatabaseTypes.SqlServer, "GetType", false, DisplayName = $"TphWhereTestsDerivedType {DatabaseTypes.SqlServer} GetType")]
    public async Task ExecuteUpsertGetCountAsync_TphWhereTestsDerivedType_ThrowsInvalidOperationException(string databaseType, string typeTest, bool rowExists)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddMappedEntities)
            .ConfigureAwait(false);

        if (rowExists)
        {
            context.Add(new Dog { Name = "Rex", Breed = "Collie" });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            context.ChangeTracker.Clear();
        }

        Expression<Func<Animal, bool>> predicate = ExecuteUpdateTestUtils.GetDerivedTypeTest(typeTest);

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => context.Set<Animal>()
                .Where(predicate)
                .ExecuteUpsertGetCountAsync(builder => builder.SetProperty(e => e.Name, "Max"), cancellationToken: cancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.AreEqual("ExecuteUpsertGetCountAsync doesn't support a Where that tests the type of the entity (Dog), as it would insert a row of type Animal, which the update wouldn't find. Use OfType<Dog>() to upsert a row of type Dog.", exception.Message, "Unexpected exception message");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<Animal> rows = await context.Set<Animal>().AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

        Assert.HasCount(rowExists ? 1 : 0, rows, "Unexpected count");
        Assert.IsTrue(rows.All(r => r.Name == "Rex"), "The row has been updated");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync on the base type of a table-per-hierarchy inheritance hierarchy with OfType for a derived type.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="rowExists">If true the row exists so it is updated, else it is inserted.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>OfType, rather than a Where that tests the type, makes the query a query on the derived type, so the row inserted is of that type.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"TphOfTypeDerivedType {DatabaseTypes.Sqlite} Update")]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"TphOfTypeDerivedType {DatabaseTypes.Sqlite} Insert")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"TphOfTypeDerivedType {DatabaseTypes.SqlServer} Update")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"TphOfTypeDerivedType {DatabaseTypes.SqlServer} Insert")]
    public async Task ExecuteUpsertGetCountAsync_TphOfTypeDerivedType_UpsertsRow(string databaseType, bool rowExists)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: ExecuteUpdateTestUtils.AddMappedEntities)
            .ConfigureAwait(false);

        if (rowExists)
        {
            context.Add(new Dog { Name = "Rex", Breed = "Collie" });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            context.ChangeTracker.Clear();
        }

        // ACT
        int upsertRowCount = await context.Set<Animal>()
            .OfType<Dog>()
            .Where(e => e.Name == "Rex")
            .ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder => builder.SetProperty(e => e.Breed, "Spaniel"),
                insertSetPropertyCalls: builder => builder
                    .SetProperty(e => e.Name, "Rex")
                    .SetProperty(e => e.Breed, "Spaniel"),
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<Animal> rows = await context.Set<Animal>().AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected count");
        Dog? dog = rows[0] as Dog;
        Assert.IsNotNull(dog, "The row was not read back as a Dog");
        Assert.AreEqual("Spaniel", dog.Breed, "Unexpected breed");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync inserting a record with update parameters only, when an update value reads a column.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Without insert parameters the insert uses the update's, but an insert has no row to read a column from, so it must throw a clear exception,
    /// and leave no transaction open and nothing inserted.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"NoRowUpdateValueReadsColumn {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"NoRowUpdateValueReadsColumn {DatabaseTypes.SqlServer}")]
    public async Task ExecuteUpsertGetCountAsync_NoRowUpdateValueReadsColumn_ThrowsInvalidOperationException(string databaseType)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions())
            .ConfigureAwait(false);

        await DatabaseUtils.CreateTestTableEntriesAsync(context, "Original TestValue", 1, cancellationToken).ConfigureAwait(false);

        IQueryable<TestTable1> source = context.TestTable1.Where(e => e.Id == -1);

        // ACT / ASSERT
        InvalidOperationException exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => source.ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder => builder.SetProperty(e => e.TestField, e => e.TestField + " Updated"),
                cancellationToken: cancellationToken),
            "Unexpected exception")
            .ConfigureAwait(false);

        Assert.AreEqual(ExecuteUpdateTestUtils.GetValueReadsColumnMessage(nameof(ExecuteUpdateExtensions.ExecuteInsertAsync)), exception.Message, "Unexpected exception message");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        int rowCount = await context.TestTable1.CountAsync(cancellationToken).ConfigureAwait(false);
        Assert.AreEqual(1, rowCount, "A row was inserted");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync on a shared type entity (a property bag).
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="rowExists">If true the row exists so it is updated, else it is inserted.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// A shared type entity is only known by its name, which must be found from the query. On SQL Server the upsert adds its lock hints to
    /// the property bag's table through the <c>TableHintsBuilder.For</c> overload that takes the entity type.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"SharedTypeEntity {DatabaseTypes.Sqlite} Update")]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"SharedTypeEntity {DatabaseTypes.Sqlite} Insert")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"SharedTypeEntity {DatabaseTypes.SqlServer} Update")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"SharedTypeEntity {DatabaseTypes.SqlServer} Insert")]
    public async Task ExecuteUpsertGetCountAsync_SharedTypeEntity_UpsertsRow(string databaseType, bool rowExists)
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

        if (rowExists)
        {
            propertyBags.Add(new Dictionary<string, object> { ["Id"] = 1L, ["Name"] = "Bag" });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            context.ChangeTracker.Clear();
        }

        // ACT
        int upsertRowCount = await propertyBags
            .Where(e => EF.Property<long>(e, "Id") == 1L)
            .ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder => builder.SetProperty(e => EF.Property<string>(e, "Name"), "Upserted"),
                insertSetPropertyCalls: builder => builder
                    .SetProperty(e => EF.Property<long>(e, "Id"), 1L)
                    .SetProperty(e => EF.Property<string>(e, "Name"), "Upserted"),
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        List<Dictionary<string, object>> rows = await propertyBags.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

        Assert.HasCount(1, rows, "Unexpected count");
        Assert.AreEqual(1L, rows[0]["Id"], "Unexpected Id");
        Assert.AreEqual("Upserted", rows[0]["Name"], "Unexpected name");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync on an entity with a complex type.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="rowExists">If true the row exists so it is updated, else it is inserted.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>A complex type is stored in the entity's own columns, so its properties can be updated and inserted.</remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"ComplexType {DatabaseTypes.Sqlite} Update")]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"ComplexType {DatabaseTypes.Sqlite} Insert")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"ComplexType {DatabaseTypes.SqlServer} Update")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"ComplexType {DatabaseTypes.SqlServer} Insert")]
    public async Task ExecuteUpsertGetCountAsync_ComplexType_UpsertsRow(string databaseType, bool rowExists)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.AddCustomer(modelBuilder, owned: false))
            .ConfigureAwait(false);

        if (rowExists)
        {
            context.Add(new Customer { Name = "Fred", Address = new Address { City = "Paris" } });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            context.ChangeTracker.Clear();
        }

        // ACT
        int upsertRowCount = await context.Set<Customer>()
            .Where(e => e.Name == "Fred")
            .ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder => builder.SetProperty(e => e.Address.City, "London"),
                insertSetPropertyCalls: builder => builder
                    .SetProperty(e => e.Name, "Fred")
                    .SetProperty(e => e.Address.City, "London"),
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        Customer row = await context.Set<Customer>().AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(false);

        Assert.AreEqual("Fred", row.Name, "Unexpected name");
        Assert.AreEqual("London", row.Address.City, "Unexpected city");
    }

    /// <summary>
    /// Test ExecuteUpsertGetCountAsync on an entity with an owned type stored in the same table.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <param name="rowExists">If true the row exists so it is updated, else it is inserted.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Unlike ExecuteUpsertGetRowsAsync, ExecuteUpsertGetCountAsync doesn't read the rows back, so an owned type stored in the entity's own
    /// columns doesn't stop it.
    /// </remarks>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, true, DisplayName = $"OwnedType {DatabaseTypes.Sqlite} Update")]
    [DataRow(DatabaseTypes.Sqlite, false, DisplayName = $"OwnedType {DatabaseTypes.Sqlite} Insert")]
    [DataRow(DatabaseTypes.SqlServer, true, DisplayName = $"OwnedType {DatabaseTypes.SqlServer} Update")]
    [DataRow(DatabaseTypes.SqlServer, false, DisplayName = $"OwnedType {DatabaseTypes.SqlServer} Insert")]
    public async Task ExecuteUpsertGetCountAsync_OwnedType_UpsertsRow(string databaseType, bool rowExists)
    {
        // ARRANGE
        CancellationToken cancellationToken = this._testContext.CancellationToken;

        using Context context = await DatabaseUtils.OpenDatabaseAsync(
            this._testContext,
            databaseType,
            customConfigurationActions: optionsBuilder => optionsBuilder.UseExecuteUpdateExtensions(),
            customModelCreationActions: modelBuilder => ExecuteUpdateTestUtils.AddCustomer(modelBuilder, owned: true))
            .ConfigureAwait(false);

        if (rowExists)
        {
            context.Add(new Customer { Name = "Fred", Address = new Address { City = "Paris" } });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            context.ChangeTracker.Clear();
        }

        // ACT
        int upsertRowCount = await context.Set<Customer>()
            .Where(e => e.Name == "Fred")
            .ExecuteUpsertGetCountAsync(
                updateSetPropertyCalls: builder => builder.SetProperty(e => e.Address.City, "London"),
                insertSetPropertyCalls: builder => builder
                    .SetProperty(e => e.Name, "Fred")
                    .SetProperty(e => e.Address.City, "London"),
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // ASSERT
        Assert.AreEqual(1, upsertRowCount, "Invalid count");
        Assert.IsNull(context.Database.CurrentTransaction, "A transaction has been left open");

        Customer row = await context.Set<Customer>().AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(false);

        Assert.AreEqual("Fred", row.Name, "Unexpected name");
        Assert.AreEqual("London", row.Address.City, "Unexpected city");
    }

    #endregion ExecuteUpsertGetCountAsync tests
}
