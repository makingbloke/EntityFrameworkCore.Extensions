// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using DotDoc.EntityFrameworkCore.Extensions.ExecuteUpdate;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Data;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model.ExecuteUpdate;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.ExecuteUpdate;

/// <summary>
/// Shared helpers for the Execute Update tests.
/// </summary>
internal static class ExecuteUpdateTestUtils
{
    #region internal methods

    /// <summary>
    /// Add <see cref="NavigationParent"/> and <see cref="NavigationChild"/> to the model, with the parent's children included automatically (<c>AutoInclude</c>).
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    internal static void AddAutoIncludedNavigation(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NavigationParent>().Navigation(e => e.Children).AutoInclude();
        modelBuilder.Entity<NavigationChild>();
    }

    /// <summary>
    /// Add <see cref="Customer"/> to the model, with its <see cref="Customer.Address"/> mapped as an owned type or a complex type.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="owned"><see langword="true"/> to map the address as an owned type (<c>OwnsOne</c>), <see langword="false"/> for a complex type (<c>ComplexProperty</c>).</param>
    internal static void AddCustomer(ModelBuilder modelBuilder, bool owned)
    {
        modelBuilder.Entity<Customer>(builder =>
        {
            builder.ToTable(nameof(Customer));

            if (owned)
            {
                builder.OwnsOne(e => e.Address);
            }
            else
            {
                builder.ComplexProperty(e => e.Address);
            }
        });
    }

    /// <summary>
    /// Add <see cref="MappedEntity"/>, <see cref="Animal"/> and <see cref="Dog"/> to the model.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <remarks>
    /// <see cref="MappedEntity.Name"/> is mapped to the <c>name_col</c> column, <see cref="MappedEntity.Day"/> is stored as a string, and a query filter
    /// hides soft deleted rows. <see cref="Animal"/> and <see cref="Dog"/> use table-per-hierarchy inheritance.
    /// </remarks>
    internal static void AddMappedEntities(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MappedEntity>(builder =>
        {
            builder.ToTable(nameof(MappedEntity));
            builder.Property(e => e.Name).HasColumnName("name_col");
            builder.Property(e => e.Day).HasConversion<string>().HasMaxLength(16);
            builder.HasQueryFilter(e => !e.IsDeleted);
        });

        modelBuilder.Entity<Animal>().ToTable(nameof(Animal));
        modelBuilder.Entity<Dog>();
    }

    /// <summary>
    /// Add <see cref="Animal"/> and <see cref="Dog"/> to the model with table-per-type or table-per-concrete-type inheritance.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="tablePerConcreteType"><see langword="true"/> for table-per-concrete-type (<c>UseTpcMappingStrategy</c>), <see langword="false"/> for table-per-type (<c>UseTptMappingStrategy</c>).</param>
    internal static void AddAnimals(ModelBuilder modelBuilder, bool tablePerConcreteType)
    {
        modelBuilder.Entity<Animal>(builder =>
        {
            if (tablePerConcreteType)
            {
                builder.UseTpcMappingStrategy();
            }
            else
            {
                builder.UseTptMappingStrategy();
            }

            builder.ToTable(nameof(Animal));
        });

        modelBuilder.Entity<Dog>().ToTable(nameof(Dog));
    }

    /// <summary>
    /// Add the abstract <see cref="Vehicle"/> and <see cref="Car"/> to the model, with table-per-hierarchy inheritance.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    internal static void AddVehicles(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Vehicle>().ToTable(nameof(Vehicle));
        modelBuilder.Entity<Car>();
    }

    /// <summary>
    /// Assert that a context's <see cref="ExecuteUpdateState"/> holds no call (as it should once a call has finished).
    /// </summary>
    /// <param name="context">The context.</param>
    internal static void AssertStateCleared(DbContext context)
    {
        ExecuteUpdateState state = context.GetService<ExecuteUpdateState>();

        Assert.AreEqual(QueryType.Unknown, state.QueryType, "The query type has not been cleared.");
        Assert.IsNull(state.Sql, "The SQL has not been cleared.");
        Assert.IsNull(state.Parameters, "The parameters have not been cleared.");
    }

    /// <summary>
    /// Assert that an exception is the one thrown when a get rows method is called on <see cref="TestTable1"/> without the
    /// RETURNING (SQLite) / OUTPUT (SQL Server) clause.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <param name="databaseType">Database type.</param>
    /// <param name="methodName">The name of the method that requires the clause.</param>
    internal static void AssertReturningClauseNotUsedException(NotSupportedException exception, string databaseType, string methodName)
    {
        string expectedMessage = databaseType switch
        {
            DatabaseTypes.Sqlite => $"{methodName} requires the RETURNING clause, but the table {nameof(TestTable1)} is configured with UseSqlReturningClause(false).",
            DatabaseTypes.SqlServer => $"{methodName} requires the OUTPUT clause, but the table {nameof(TestTable1)} is configured with UseSqlOutputClause(false).",
            _ => throw new UnsupportedDatabaseTypeException()
        };

        Assert.AreEqual(expectedMessage, exception.Message, "Unexpected exception message");
    }

    /// <summary>
    /// Get a predicate that tests whether an <see cref="Animal"/> is a <see cref="Dog"/>.
    /// </summary>
    /// <param name="typeTest">How the predicate tests the type: <c>is</c>, <c>as</c>, <c>cast</c> or <c>GetType</c>.</param>
    /// <returns>The predicate.</returns>
    internal static Expression<Func<Animal, bool>> GetDerivedTypeTest(string typeTest)
    {
        return typeTest switch
        {
            "is" => e => e is Dog && e.Name == "Rex",
            "as" => e => (e as Dog)!.Breed == "Collie",
            "cast" => e => ((Dog)e).Breed == "Collie",
            "GetType" => e => e.GetType() == typeof(Dog),
            _ => throw new ArgumentException($"Unknown type test {typeTest}", nameof(typeTest))
        };
    }

    /// <summary>
    /// Get the message of the exception thrown when an insert or upsert is called on an entity type of the hierarchy added by
    /// <see cref="AddAnimals"/> that EF Core reads from more than one table.
    /// </summary>
    /// <param name="methodName">The name of the method called.</param>
    /// <param name="entityTypeName">The name of the entity type: <see cref="Animal"/> or <see cref="Dog"/>.</param>
    /// <returns>The message.</returns>
    internal static string GetMoreThanOneTableMessage(string methodName, string entityTypeName)
    {
        return $"{methodName} does not support {entityTypeName}, as EF Core reads it from more than one table ({nameof(Animal)}, {nameof(Dog)}), and a row can only be inserted from a query on one table. This is the case for an inheritance hierarchy mapped with TPT, and for a type with derived types mapped with TPC.";
    }

    /// <summary>
    /// Get the message of the exception thrown when an insert into <see cref="TestTable1"/> has a value that reads <see cref="TestTable1.TestField"/>.
    /// </summary>
    /// <param name="methodName">The name of the insert method the SQL is generated for.</param>
    /// <returns>The message.</returns>
    internal static string GetValueReadsColumnMessage(string methodName)
    {
        return $"{methodName} cannot use a value that reads a column of the table being inserted into ({nameof(TestTable1)}.{nameof(TestTable1.TestField)}), as an insert has no row to read it from. For an upsert, set the insert's values with insertSetPropertyCalls.";
    }

    /// <summary>
    /// Hold a read lock on the test's SQLite database from another connection, as another reader would, then release it after a while.
    /// </summary>
    /// <param name="testContext">The MSTest test context, for the test's database and cancellation token.</param>
    /// <param name="holdFor">How long to hold the lock.</param>
    /// <returns>A <see cref="Task"/> that completes when the lock has been released.</returns>
    /// <remarks>
    /// The lock is held when this returns: the other connection has read the database in a transaction, which keeps SQLite's shared lock
    /// until it commits. A connection that wants to commit a write has to wait for it.
    /// </remarks>
    internal static Task HoldSqliteReadLock(TestContext testContext, TimeSpan holdFor)
    {
        SqliteConnection connection = new(DatabaseUtils.GetConnectionString(testContext, DatabaseTypes.Sqlite));
        connection.Open();

        SqliteTransaction transaction = connection.BeginTransaction(deferred: true);

        using (SqliteCommand command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master";
            command.ExecuteScalar();
        }

        return ReleaseSqliteReadLockAsync(connection, transaction, holdFor, testContext.CancellationToken);
    }

    /// <summary>
    /// Turn off the RETURNING (SQLite) / OUTPUT (SQL Server) clause for <see cref="TestTable1"/>.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="databaseType">Database type.</param>
    internal static void TurnOffReturningClause(ModelBuilder modelBuilder, string databaseType)
    {
        modelBuilder.Entity<TestTable1>()
            .ToTable(tableBuilder =>
            {
                switch (databaseType)
                {
                    case DatabaseTypes.Sqlite:
                        tableBuilder.UseSqlReturningClause(false);
                        break;

                    case DatabaseTypes.SqlServer:
                        tableBuilder.UseSqlOutputClause(false);
                        break;

                    default:
                        throw new UnsupportedDatabaseTypeException();
                }
            });
    }

    #endregion internal methods

    #region private methods

    /// <summary>
    /// Release the read lock held by <see cref="HoldSqliteReadLock"/> after a while.
    /// </summary>
    /// <param name="connection">The connection holding the lock.</param>
    /// <param name="transaction">The transaction holding the lock.</param>
    /// <param name="holdFor">How long to hold the lock.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    private static async Task ReleaseSqliteReadLockAsync(SqliteConnection connection, SqliteTransaction transaction, TimeSpan holdFor, CancellationToken cancellationToken)
    {
        await using ConfiguredAsyncDisposable configuredConnection = connection.ConfigureAwait(false);
        await using ConfiguredAsyncDisposable configuredTransaction = transaction.ConfigureAwait(false);

        await Task.Delay(holdFor, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    #endregion private methods
}
