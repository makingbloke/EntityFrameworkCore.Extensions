// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Data;
using DotDoc.EntityFrameworkCore.Extensions.Utilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.Utilities;

/// <summary>
/// Tests for DoesDatabaseExist extensions.
/// </summary>
[TestClass]
public class DoesDatabaseExistTests
{
    #region private fields

    /// <summary>
    /// The MSTest <see cref="TestContext"/> for the current test.
    /// </summary>
    private readonly TestContext _testContext;

    #endregion private fields

    #region public constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="DoesDatabaseExistTests"/> class.
    /// </summary>
    /// <param name="testContext">The MSTest test context.</param>
    public DoesDatabaseExistTests(TestContext testContext)
    {
        this._testContext = testContext;
    }

    #endregion public constructors

    #region DoesDatabaseExistAsync tests

    /// <summary>
    /// Test DoesDatabaseExistAsync with a Null DatabaseFacade Database parameter.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    public async Task DoesDatabaseExistAsync_NullDatabase_ThrowsArgumentNullException()
    {
        // ARRANGE
        DatabaseFacade database = null!;

        // ACT / ASSERT
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => database.DoesDatabaseExistAsync(this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);
    }

    /// <summary>
    /// Test DoesDatabaseExistAsync when database exists.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"DatabaseExists {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"DatabaseExists {DatabaseTypes.SqlServer}")]
    public async Task DoesDatabaseExistAsync_DatabaseExists_ReturnsTrue(string databaseType)
    {
        // ARRANGE
        using Context context = await DatabaseUtils.OpenDatabaseAsync(this._testContext, databaseType).ConfigureAwait(false);

        // ACT
        bool result = await context.Database.DoesDatabaseExistAsync(this._testContext.CancellationToken).ConfigureAwait(false);

        // ASSERT
        Assert.IsTrue(result, "Database does not exist");
    }

    /// <summary>
    /// Test DoesDatabaseExistAsync when database does not exist.
    /// </summary>
    /// <param name="databaseType">Database type.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [TestMethod]
    [DataRow(DatabaseTypes.Sqlite, DisplayName = $"DatabaseMissing {DatabaseTypes.Sqlite}")]
    [DataRow(DatabaseTypes.SqlServer, DisplayName = $"DatabaseMissing {DatabaseTypes.SqlServer}")]
    public async Task DoesDatabaseExistAsync_DatabaseMissing_ReturnsFalse(string databaseType)
    {
        // ARRANGE
        // The SQL Server connection string uses the same server and login as the other tests (see DatabaseUtils.SqlServerConnectionStringVariable).
        string connectionString = databaseType switch
        {
            DatabaseTypes.Sqlite => DatabaseUtils.GetSqliteConnectionString(Path.Combine(this._testContext.TestTempDirectory!, "NonExistent.db")),
            DatabaseTypes.SqlServer => DatabaseUtils.GetSqlServerConnectionString("NonExistentDatabase"),
            _ => throw new UnsupportedDatabaseTypeException()
        };

        using Context context = new(databaseType, connectionString);

        // ACT
        bool result = await context.Database.DoesDatabaseExistAsync(this._testContext.CancellationToken).ConfigureAwait(false);

        // ASSERT
        Assert.IsFalse(result, "Database exists");
    }

    /// <summary>
    /// Test DoesDatabaseExistAsync with a database provider that is not relational.
    /// </summary>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <remarks>Uses the EF Core in-memory provider, which is not relational. No database is opened.</remarks>
    [TestMethod]
    public async Task DoesDatabaseExistAsync_NonRelationalProvider_ThrowsInvalidOperationException()
    {
        // ARRANGE
        DbContextOptions options = new DbContextOptionsBuilder()
            .UseInMemoryDatabase(nameof(this.DoesDatabaseExistAsync_NonRelationalProvider_ThrowsInvalidOperationException))
            .Options;

        using DbContext context = new(options);

        // ACT / ASSERT
        InvalidOperationException e = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => context.Database.DoesDatabaseExistAsync(this._testContext.CancellationToken), "Unexpected exception").ConfigureAwait(false);
        Assert.Contains("is not a relational provider", e.Message, "Unexpected exception message");
    }

    #endregion DoesDatabaseExistAsync tests
}
