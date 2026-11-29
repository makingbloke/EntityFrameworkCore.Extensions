// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using Microsoft.Data.Sqlite;
using System.Diagnostics.CodeAnalysis;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.Data;

/// <summary>
/// Cleanup after tests.
/// </summary>
[TestClass]
[SuppressMessage("Blocker Code Smell", "S2187:Test classes should contain at least one test case", Justification = "MSTest only runs a global test cleanup method in a test class.")]
public static class TestCleanup
{
    #region test lifecycle

    /// <summary>
    /// Cleanup after a test.
    /// </summary>
    /// <param name="testContext">The MSTest test context.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    [GlobalTestCleanup]
    public static async Task GlobalTestCleanupAsync(TestContext testContext)
    {
        // Each test's SQLite database is a file in its own temp folder, which MSTest deletes after a test that passes.
        // Microsoft.Data.Sqlite keeps closed connections in a pool with the file still open, so the pools must be cleared
        // first, otherwise the directory can't be deleted.
        SqliteConnection.ClearAllPools();

        // Each test has its own SQL Server database. It's dropped after a test that passes, and kept after a failure
        // so it can be examined.
        await DatabaseUtils.DropSqlServerTestDatabaseAsync(testContext).ConfigureAwait(false);
    }

    #endregion test lifecycle
}
