// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.CustomQueryGenerators;
using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using DotDoc.EntityFrameworkCore.Extensions.TableHints;
using DotDoc.EntityFrameworkCore.Extensions.Utilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Sqlite.Query.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Query.Internal;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;
using System.Transactions;

namespace DotDoc.EntityFrameworkCore.Extensions.ExecuteUpdate;

/// <summary>
/// Execute Update Extensions.
/// </summary>
public static class ExecuteUpdateExtensions
{
    #region private fields

    /// <summary>
    /// The <see cref="ReadDerivedRowsAsync{TRoot, TSource}"/> method, which is called with the root type of a hierarchy only known at run time.
    /// </summary>
    [SuppressMessage("Major Code Smell", "S3011:Reflection should not be used to increase accessibility of classes, methods, or fields", Justification = "The method is this class's own private method, called with a type only known at run time.")]
    private static readonly MethodInfo ReadDerivedRowsMethod = typeof(ExecuteUpdateExtensions).GetMethod(nameof(ReadDerivedRowsAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    #endregion private fields

    #region public UseExecuteUpdateExtensions methods

    /// <summary>
    /// Use the Execute Update Extensions.
    /// </summary>
    /// <param name="optionsBuilder">The builder being used to configure the context.</param>
    /// <returns>The same builder instance so multiple calls can be chained.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="optionsBuilder"/> is <see langword="null"/>.</exception>
    /// <exception cref="UnsupportedDatabaseTypeException">The database provider is not SQLite or SQL Server.</exception>
    public static DbContextOptionsBuilder UseExecuteUpdateExtensions(this DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);

        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder)
            .AddOrUpdateExtension(new ExecuteUpdateOptionsExtension());

        optionsBuilder
            .UseCustomQueryGenerator()
            .AddInterceptors(ExecuteUpdateInterceptor.Instance);

        return optionsBuilder;
    }

    #endregion public UseExecuteUpdateExtensions methods

    #region public ExecuteDeleteGetCountAsync methods

    /// <summary>
    /// Deletes all database rows for the entity instances which match the LINQ query from the database.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">An <see cref="IQueryable{TSource}" /> whose elements to test for a condition.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>The number of rows deleted in the database.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    public static Task<int> ExecuteDeleteGetCountAsync<TSource>(this IQueryable<TSource> source, CancellationToken cancellationToken = default)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(source);

        return source.ExecuteDeleteAsync(cancellationToken);
    }

    #endregion public ExecuteDeleteGetCountAsync methods

    #region public ExecuteDeleteGetRowsAsync methods

    /// <summary>
    /// Deletes all database rows for the entity instances which match the LINQ query from the database.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">An <see cref="IQueryable{TSource}" /> whose elements to test for a condition.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>An <see cref="IList{TSource}"/> containing the deleted rows.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> is not an EF Core query.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational, <see cref="UseExecuteUpdateExtensions"/> was not called when configuring the DbContext, another extension library has replaced its query generator, another ExecuteUpdate call is in progress on the DbContext, or the query uses an operator that can't be used in a delete.</exception>
    /// <exception cref="NotSupportedException">The table is configured with <c>UseSqlOutputClause(false)</c> (SQL Server) / <c>UseSqlReturningClause(false)</c> (SQLite), the entity type (or a type derived from it) has an owned type (<c>OwnsOne</c> / <c>OwnsMany</c>), or the entity type is in an inheritance hierarchy mapped with TPT or TPC (<c>UseTptMappingStrategy</c> / <c>UseTpcMappingStrategy</c>).</exception>
    /// <remarks>
    /// The delete runs in the caller's transaction if there is one, otherwise in one of its own that is only committed once the rows have
    /// been read, so a cancellation before then leaves nothing deleted.
    /// The rows returned don't include related entities, even ones the model includes automatically (<c>AutoInclude</c>).
    /// </remarks>
    public static async Task<IList<TSource>> ExecuteDeleteGetRowsAsync<TSource>(this IQueryable<TSource> source, CancellationToken cancellationToken = default)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(source);

        DbContext context = source.GetDbContext();
        ExecuteUpdateState state = GetExecuteUpdateState(context, nameof(ExecuteDeleteGetRowsAsync));
        ThrowIfEntityTypeNotSupported(source, context, nameof(ExecuteDeleteGetRowsAsync));

        state.SetQueryType(QueryType.DeleteGetRows);

        try
        {
            // Execute the delete and capture SQL and parameters (This just generates the SQL, it is not executed).
            await source
                .TagWithExecuteUpdate(QueryType.DeleteGetRows)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);

            if (state.Sql is null || state.Parameters is null)
            {
                throw new InvalidOperationException("The SQL for the delete was not captured.");
            }

            // Execute the delete and get the deleted rows, in a transaction.
            List<TSource> results = await ExecuteInTransactionAsync(
                context,
                cancellationToken => ReadRowsAsync(source, context, state.Sql, state.Parameters, cancellationToken),
                cancellationToken)
                .ConfigureAwait(false);

            return results;
        }
        finally
        {
            await state.ResetStateAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    #endregion public ExecuteDeleteGetRowsAsync methods

    #region public ExecuteInsertAsync methods

    /// <summary>
    /// Insert a database row.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">The table to insert the row into (e.g. <c>context.Set&lt;T&gt;()</c>), with no query operators.</param>
    /// <param name="setPropertyCalls">A method containing set property statements specifying the values of the inserted row's properties. A value can't read a column (e.g. <c>x => x.Value + 1</c>), as an insert has no row to read it from.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>A <see cref="Task"/> that represents the asynchronous operation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="setPropertyCalls"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> is not an EF Core query.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational, <see cref="UseExecuteUpdateExtensions"/> was not called when configuring the DbContext, another extension library has replaced its query generator, another ExecuteUpdate call is in progress on the DbContext, the entity type is abstract, the query is more than the table (e.g. it has a <c>Where</c> or <c>OrderBy</c>), or a value reads a column.</exception>
    /// <exception cref="NotSupportedException">EF Core reads the entity type from more than one table: it's in an inheritance hierarchy mapped with TPT (<c>UseTptMappingStrategy</c>), or it has derived types and is mapped with TPC (<c>UseTpcMappingStrategy</c>).</exception>
    /// <remarks>
    /// For an entity type in a table-per-hierarchy inheritance hierarchy, the discriminator is set to the entity type's value, as <c>SaveChanges</c> does,
    /// unless <paramref name="setPropertyCalls"/> sets it.
    /// </remarks>
    public static async Task ExecuteInsertAsync<TSource>(this IQueryable<TSource> source, Action<UpdateSettersBuilder<TSource>> setPropertyCalls, CancellationToken cancellationToken = default)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(setPropertyCalls);

        DbContext context = source.GetDbContext();
        _ = GetExecuteUpdateState(context, nameof(ExecuteInsertAsync));
        string entityTypeName = GetInsertEntityTypeName(source, context, nameof(ExecuteInsertAsync));

        // The tag tells the custom query generator to generate an INSERT rather than an UPDATE, and the entity type of the row.
        // Global query filters are ignored, as EF Core would otherwise add them to the query as a WHERE, which
        // an INSERT cannot have, and they limit the rows read, which an INSERT doesn't do.
        await source
            .IgnoreQueryFilters()
            .TagWithExecuteUpdate(QueryType.Insert, entityTypeName)
            .ExecuteUpdateAsync(
                setPropertyCalls,
                cancellationToken)
            .ConfigureAwait(false);
    }

    #endregion public ExecuteInsertAsync methods

    #region public ExecuteInsertGetRowAsync methods

    /// <summary>
    /// Insert a database row.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">The table to insert the row into (e.g. <c>context.Set&lt;T&gt;()</c>), with no query operators.</param>
    /// <param name="setPropertyCalls">A method containing set property statements specifying the values of the inserted row's properties. A value can't read a column (e.g. <c>x => x.Value + 1</c>), as an insert has no row to read it from.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>An instance of the <typeparamref name="TSource"/> containing the inserted row.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="setPropertyCalls"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> is not an EF Core query.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational, <see cref="UseExecuteUpdateExtensions"/> was not called when configuring the DbContext, another extension library has replaced its query generator, another ExecuteUpdate call is in progress on the DbContext, the entity type is abstract, the query is more than the table (e.g. it has a <c>Where</c> or <c>OrderBy</c>), or a value reads a column.</exception>
    /// <exception cref="NotSupportedException">The table is configured with <c>UseSqlOutputClause(false)</c> (SQL Server) / <c>UseSqlReturningClause(false)</c> (SQLite), the entity type (or a type derived from it) has an owned type (<c>OwnsOne</c> / <c>OwnsMany</c>), or the entity type is in an inheritance hierarchy mapped with TPT or TPC (<c>UseTptMappingStrategy</c> / <c>UseTpcMappingStrategy</c>).</exception>
    /// <remarks>
    /// For an entity type in a table-per-hierarchy inheritance hierarchy, the discriminator is set to the entity type's value, as <c>SaveChanges</c> does,
    /// unless <paramref name="setPropertyCalls"/> sets it.
    /// The insert runs in the caller's transaction if there is one, otherwise in one of its own that is only committed once the row has
    /// been read, so a cancellation before then leaves nothing inserted.
    /// The row returned doesn't include related entities, even ones the model includes automatically (<c>AutoInclude</c>).
    /// </remarks>
    public static async Task<TSource> ExecuteInsertGetRowAsync<TSource>(this IQueryable<TSource> source, Action<UpdateSettersBuilder<TSource>> setPropertyCalls, CancellationToken cancellationToken = default)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(setPropertyCalls);

        DbContext context = source.GetDbContext();
        ExecuteUpdateState state = GetExecuteUpdateState(context, nameof(ExecuteInsertGetRowAsync));
        ThrowIfEntityTypeNotSupported(source, context, nameof(ExecuteInsertGetRowAsync));
        string entityTypeName = GetInsertEntityTypeName(source, context, nameof(ExecuteInsertGetRowAsync));

        state.SetQueryType(QueryType.InsertGetRow);

        try
        {
            // Execute the insert and capture SQL and parameters (This just generates the SQL, it is not executed).
            // Global query filters are ignored, as EF Core would otherwise add them to the query as a WHERE, which
            // an INSERT cannot have, and they limit the rows read, which an INSERT doesn't do.
            await source
                .IgnoreQueryFilters()
                .TagWithExecuteUpdate(QueryType.InsertGetRow, entityTypeName)
                .ExecuteUpdateAsync(
                    setPropertyCalls,
                    cancellationToken)
                .ConfigureAwait(false);

            if (state.Sql is null || state.Parameters is null)
            {
                throw new InvalidOperationException("The SQL for the insert was not captured.");
            }

            // Execute the insert and get the inserted rows, in a transaction.
            List<TSource> results = await ExecuteInTransactionAsync(
                context,
                cancellationToken => ReadRowsAsync(source, context, state.Sql, state.Parameters, cancellationToken),
                cancellationToken)
                .ConfigureAwait(false);

            if (results.Count != 1)
            {
                throw new InvalidOperationException($"Unexpected entry count from insert: {results.Count}");
            }

            return results[0];
        }
        finally
        {
            await state.ResetStateAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    #endregion public ExecuteInsertGetRowAsync methods

    #region public ExecuteUpdateGetCountAsync methods

    /// <summary>
    /// Updates all database rows for the entity instances which match the LINQ query from the database.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">An <see cref="IQueryable{TSource}" /> whose elements to test for a condition.</param>
    /// <param name="setPropertyCalls">A method containing set property statements specifying properties to update.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>The number of rows updated in the database.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="setPropertyCalls"/> is <see langword="null"/>.</exception>
    public static Task<int> ExecuteUpdateGetCountAsync<TSource>(this IQueryable<TSource> source, Action<UpdateSettersBuilder<TSource>> setPropertyCalls, CancellationToken cancellationToken = default)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(setPropertyCalls);

        return source.ExecuteUpdateAsync(setPropertyCalls, cancellationToken);
    }

    #endregion public ExecuteUpdateGetCountAsync methods

    #region public ExecuteUpdateGetRowsAsync methods

    /// <summary>
    /// Updates all database rows for the entity instances which match the LINQ query from the database.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">An <see cref="IQueryable{TSource}" /> whose elements to test for a condition.</param>
    /// <param name="setPropertyCalls">A method containing set property statements specifying properties to update.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>An <see cref="IList{TSource}"/> containing the updated rows.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="setPropertyCalls"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> is not an EF Core query.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational, <see cref="UseExecuteUpdateExtensions"/> was not called when configuring the DbContext, another extension library has replaced its query generator, another ExecuteUpdate call is in progress on the DbContext, or the query uses an operator that can't be used in an update.</exception>
    /// <exception cref="NotSupportedException">The table is configured with <c>UseSqlOutputClause(false)</c> (SQL Server) / <c>UseSqlReturningClause(false)</c> (SQLite), the entity type (or a type derived from it) has an owned type (<c>OwnsOne</c> / <c>OwnsMany</c>), or the entity type is in an inheritance hierarchy mapped with TPT or TPC (<c>UseTptMappingStrategy</c> / <c>UseTpcMappingStrategy</c>).</exception>
    /// <remarks>
    /// The update runs in the caller's transaction if there is one, otherwise in one of its own that is only committed once the rows have
    /// been read, so a cancellation before then leaves nothing updated.
    /// The rows returned don't include related entities, even ones the model includes automatically (<c>AutoInclude</c>).
    /// </remarks>
    public static async Task<IList<TSource>> ExecuteUpdateGetRowsAsync<TSource>(this IQueryable<TSource> source, Action<UpdateSettersBuilder<TSource>> setPropertyCalls, CancellationToken cancellationToken = default)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(setPropertyCalls);

        DbContext context = source.GetDbContext();
        ExecuteUpdateState state = GetExecuteUpdateState(context, nameof(ExecuteUpdateGetRowsAsync));
        ThrowIfEntityTypeNotSupported(source, context, nameof(ExecuteUpdateGetRowsAsync));

        state.SetQueryType(QueryType.UpdateGetRows);

        try
        {
            // Execute the update and capture SQL and parameters (This just generates the SQL, it is not executed).
            await source
                .TagWithExecuteUpdate(QueryType.UpdateGetRows)
                .ExecuteUpdateAsync(
                    setPropertyCalls,
                    cancellationToken)
                .ConfigureAwait(false);

            if (state.Sql is null || state.Parameters is null)
            {
                throw new InvalidOperationException("The SQL for the update was not captured.");
            }

            // Execute the update and get the updated rows, in a transaction.
            List<TSource> results = await ExecuteInTransactionAsync(
                context,
                cancellationToken => ReadRowsAsync(source, context, state.Sql, state.Parameters, cancellationToken),
                cancellationToken)
                .ConfigureAwait(false);

            return results;
        }
        finally
        {
            await state.ResetStateAsync(CancellationToken.None).ConfigureAwait(false);
        }
    }

    #endregion public ExecuteUpdateGetRowsAsync methods

    #region public ExecuteUpsertGetCountAsync methods

    /// <summary>
    /// Update the entity instances which match the LINQ query from the database or insert an entry if none exist.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">An <see cref="IQueryable{TSource}" /> whose elements to test for a condition.</param>
    /// <param name="updateSetPropertyCalls">A method containing set property statements specifying properties to update.</param>
    /// <param name="insertSetPropertyCalls">A method containing set property statements specifying properties to insert - if not specified the same properties as the update are used. If an update value reads a column (e.g. <c>x => x.Value + 1</c>), this must be specified, as an insert has no row to read it from.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>The number of rows updated / inserted in the database.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="updateSetPropertyCalls"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> is not an EF Core query.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational, <see cref="UseExecuteUpdateExtensions"/> was not called when configuring the DbContext, another extension library has replaced its query generator, another ExecuteUpdate call is in progress on the DbContext, the entity type is abstract, a <c>Where</c> tests the type of the entity (e.g. <c>e is Dog</c>; use <c>OfType&lt;Dog&gt;()</c> instead), or a row has to be inserted and the query (without its <c>Where</c>) is more than the table, so it can't be used for the insert (e.g. it has an <c>OrderBy</c>), or an insert value reads a column.</exception>
    /// <exception cref="NotSupportedException">The query has table hints (<c>WithTableHints</c>) on SQL Server, or EF Core reads the entity type from more than one table: it's in an inheritance hierarchy mapped with TPT (<c>UseTptMappingStrategy</c>), or it has derived types and is mapped with TPC (<c>UseTpcMappingStrategy</c>). This is checked before anything is run, even when a row matches.</exception>
    /// <remarks>
    /// The upsert enlists in an existing transaction, or creates one, then executes the update first and if no rows are updated then executes the insert.
    /// On SQL Server the update uses table hints (HoldLock, UpdLock) to lock the rows matching the query's Where clause (including
    /// the range where a missing row would go) until the transaction ends, so a second upsert for the same row waits instead of also inserting. This means that
    /// table hints in the IQueryable are not supported for upsert on SQL Server, and the columns in the query's Where clause should be indexed, otherwise a larger
    /// range (possibly the whole table) is locked for the duration of the transaction.
    /// </remarks>
    public static async Task<int> ExecuteUpsertGetCountAsync<TSource>(this IQueryable<TSource> source, Action<UpdateSettersBuilder<TSource>> updateSetPropertyCalls, Action<UpdateSettersBuilder<TSource>>? insertSetPropertyCalls = null, CancellationToken cancellationToken = default)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(updateSetPropertyCalls);

        DbContext context = source.GetDbContext();

        ThrowIfTableHintsPresent(source, context, nameof(ExecuteUpsertGetCountAsync));
        _ = GetExecuteUpdateState(context, nameof(ExecuteUpsertGetCountAsync));

        // The insert would reject an abstract entity type, but only when no row matches, so it's checked here so that the call fails whatever
        // the data. The insert's query shape is still only checked by the custom query generator when it writes the INSERT.
        _ = GetInsertEntityTypeName(source, context, nameof(ExecuteUpsertGetCountAsync));
        ThrowIfWhereTestsEntityType(source, nameof(ExecuteUpsertGetCountAsync));

        // SQL Server supports MERGE which can be used to do an upsert but requires extra work to ensure the Update and Insert are run inside the same
        // transaction. SQLite does not support MERGE but has an INSERT ... ON CONFLICT DO UPDATE syntax. The problem with this is that it requires the
        // set property calls to update a value with a unique constraint of some kind to determine if the row exists and any values not set in the update
        // are reset to their default values. We also want to be able to optionally specify a different set of properties to update and insert for cases
        // where primary keys are generated manually. So the simplest approach is to run the update first and if no rows are updated then run the insert,
        // in one transaction. ExecuteUpsertGetRowsAsync works the same way.
        return await ExecuteInTransactionAsync(
            context,
            async cancellationToken =>
            {
                int count = await source
                    .WithTableHints(tableHints => tableHints.For(
                        FindEntityType(source, context) ?? throw new InvalidOperationException($"{typeof(TSource).Name} is not an entity type in the model."),
                        SqlServerTableHints.HoldLock,
                        SqlServerTableHints.UpdLock))
                    .ExecuteUpdateGetCountAsync(
                        updateSetPropertyCalls,
                        cancellationToken)
                    .ConfigureAwait(false);

                if (count == 0)
                {
                    IQueryable<TSource> insertSource = RemoveWhereClauseVisitor.Remove(source);

                    await insertSource
                        .ExecuteInsertAsync(
                            insertSetPropertyCalls ?? updateSetPropertyCalls,
                            cancellationToken)
                        .ConfigureAwait(false);

                    count = 1;
                }

                return count;
            },
            cancellationToken)
            .ConfigureAwait(false);
    }

    #endregion public ExecuteUpsertGetCountAsync methods

    #region public ExecuteUpsertGetRowsAsync methods

    /// <summary>
    /// Update the entity instances which match the LINQ query from the database or insert an entry if none exist.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">An <see cref="IQueryable{TSource}" /> whose elements to test for a condition.</param>
    /// <param name="updateSetPropertyCalls">A method containing set property statements specifying properties to update.</param>
    /// <param name="insertSetPropertyCalls">A method containing set property statements specifying properties to insert - if not specified the same properties as the update are used. If an update value reads a column (e.g. <c>x => x.Value + 1</c>), this must be specified, as an insert has no row to read it from.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>An <see cref="IList{TSource}"/> containing the updated / inserted rows.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="updateSetPropertyCalls"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> is not an EF Core query.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational, <see cref="UseExecuteUpdateExtensions"/> was not called when configuring the DbContext, another extension library has replaced its query generator, another ExecuteUpdate call is in progress on the DbContext, the entity type is abstract, a <c>Where</c> tests the type of the entity (e.g. <c>e is Dog</c>; use <c>OfType&lt;Dog&gt;()</c> instead), the query uses an operator that can't be used in the update, or a row has to be inserted and the query (without its <c>Where</c>) is more than the table, so it can't be used for the insert (e.g. it has an <c>OrderBy</c>), or an insert value reads a column.</exception>
    /// <exception cref="NotSupportedException">The query has table hints (<c>WithTableHints</c>) on SQL Server, the table is configured with <c>UseSqlOutputClause(false)</c> (SQL Server) / <c>UseSqlReturningClause(false)</c> (SQLite), the entity type (or a type derived from it) has an owned type (<c>OwnsOne</c> / <c>OwnsMany</c>), or the entity type is in an inheritance hierarchy mapped with TPT or TPC (<c>UseTptMappingStrategy</c> / <c>UseTpcMappingStrategy</c>).</exception>
    /// <remarks>
    /// The upsert enlists in an existing transaction, or creates one, then executes the update first and if no rows are updated then executes the insert.
    /// On SQL Server the update uses table hints (HoldLock, UpdLock) to lock the rows matching the query's Where clause (including
    /// the range where a missing row would go) until the transaction ends, so a second upsert for the same row waits instead of also inserting. This means that
    /// table hints in the IQueryable are not supported for upsert on SQL Server, and the columns in the query's Where clause should be indexed, otherwise a larger
    /// range (possibly the whole table) is locked for the duration of the transaction.
    /// The rows returned don't include related entities, even ones the model includes automatically (<c>AutoInclude</c>).
    /// </remarks>
    public static async Task<IList<TSource>> ExecuteUpsertGetRowsAsync<TSource>(this IQueryable<TSource> source, Action<UpdateSettersBuilder<TSource>> updateSetPropertyCalls, Action<UpdateSettersBuilder<TSource>>? insertSetPropertyCalls = null, CancellationToken cancellationToken = default)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(updateSetPropertyCalls);

        DbContext context = source.GetDbContext();

        ThrowIfTableHintsPresent(source, context, nameof(ExecuteUpsertGetRowsAsync));
        _ = GetExecuteUpdateState(context, nameof(ExecuteUpsertGetRowsAsync));
        ThrowIfEntityTypeNotSupported(source, context, nameof(ExecuteUpsertGetRowsAsync));

        // The update and the insert both need the RETURNING / OUTPUT clause to return their rows. The custom query generator checks it, but
        // names the method it's writing SQL for (ExecuteUpdateGetRowsAsync), and only once the transaction has begun, so it's checked here.
        FindEntityType(source, context)?.GetTableMappings().FirstOrDefault()?.Table
            .ThrowIfReturningClauseNotUsed(context.Database.GetDatabaseType(), nameof(ExecuteUpsertGetRowsAsync));

        // The insert would reject an abstract entity type, but only when no row matches, so it's checked here so that the call fails whatever
        // the data. The insert's query shape is still only checked by the custom query generator when it writes the INSERT.
        _ = GetInsertEntityTypeName(source, context, nameof(ExecuteUpsertGetRowsAsync));
        ThrowIfWhereTestsEntityType(source, nameof(ExecuteUpsertGetRowsAsync));

        return await ExecuteInTransactionAsync(
            context,
            async cancellationToken =>
            {
                IList<TSource> results = await source
                    .WithTableHints(tableHints => tableHints.For(
                        FindEntityType(source, context) ?? throw new InvalidOperationException($"{typeof(TSource).Name} is not an entity type in the model."),
                        SqlServerTableHints.HoldLock,
                        SqlServerTableHints.UpdLock))
                    .ExecuteUpdateGetRowsAsync(
                        updateSetPropertyCalls,
                        cancellationToken)
                    .ConfigureAwait(false);

                if (results.Count == 0)
                {
                    IQueryable<TSource> insertSource = RemoveWhereClauseVisitor.Remove(source);

                    results = [await insertSource
                        .ExecuteInsertGetRowAsync(
                            insertSetPropertyCalls ?? updateSetPropertyCalls,
                            cancellationToken)
                        .ConfigureAwait(false)];
                }

                return results;
            },
            cancellationToken)
            .ConfigureAwait(false);
    }

    #endregion public ExecuteUpsertGetRowsAsync methods

    #region private methods

    /// <summary>
    /// Runs the captured SQL, which returns the rows it changed (RETURNING / OUTPUT), and reads them as entities.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">The query the SQL was captured from.</param>
    /// <param name="context">The query's <see cref="DbContext"/>.</param>
    /// <param name="sql">The captured SQL, with its braces escaped.</param>
    /// <param name="parameters">The captured parameters.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>The rows.</returns>
    /// <exception cref="InvalidOperationException"><typeparamref name="TSource"/> is a shared type and its entity type can't be found in <paramref name="source"/>.</exception>
    /// <remarks>
    /// Callers run this in a transaction (<see cref="ExecuteInTransactionAsync{TResult}"/>). Outside a transaction, SQL Server commits the
    /// statement before its rows are returned, so a cancellation before they have been read would keep the change and lose the rows. In a
    /// transaction nothing is committed until the rows have been read, and a cancellation before then rolls the change back. On SQLite,
    /// outside a transaction, the statement is committed as its last row is read, and Microsoft.Data.Sqlite only waits for a busy database
    /// when a statement starts, and leaves SQLite's busy_timeout at 0, so the commit fails at once ("database is locked") if another
    /// connection is reading. In a transaction the commit is a statement of its own, which waits.
    /// </remarks>
    private static async Task<List<TSource>> ReadRowsAsync<TSource>(IQueryable<TSource> source, DbContext context, string sql, object[] parameters, CancellationToken cancellationToken)
        where TSource : class
    {
        // The rows are read through the entity type, so its mapping (column names, value converters, inheritance) is used. SqlQueryRaw
        // would read each property from the column with the same name.
        Type? rootType = context.Model.FindEntityType(typeof(TSource))?.GetRootType().ClrType;

        if (rootType is not null && rootType != typeof(TSource))
        {
            // A derived type in an inheritance hierarchy. EF Core adds a filter on the discriminator to FromSqlRaw on a derived type, which
            // wraps the SQL in a subquery, so the rows are read through the root type. They're all of the derived type, as only its rows changed.
            Task<List<TSource>> task = (Task<List<TSource>>)ReadDerivedRowsMethod
                .MakeGenericMethod(rootType, typeof(TSource))
                .Invoke(null, [context, sql, parameters, cancellationToken])!;

            return await task.ConfigureAwait(false);
        }

        return await ReadEntityRowsAsync(GetEntitySet(source, context), sql, parameters, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs the captured SQL through the root type of a derived type's inheritance hierarchy, and returns the rows as the derived type.
    /// </summary>
    /// <typeparam name="TRoot">The root type of the hierarchy.</typeparam>
    /// <typeparam name="TSource">The derived type.</typeparam>
    /// <param name="context">The query's <see cref="DbContext"/>.</param>
    /// <param name="sql">The captured SQL, with its braces escaped.</param>
    /// <param name="parameters">The captured parameters.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>The rows.</returns>
    private static async Task<List<TSource>> ReadDerivedRowsAsync<TRoot, TSource>(DbContext context, string sql, object[] parameters, CancellationToken cancellationToken)
        where TRoot : class
        where TSource : class, TRoot
    {
        List<TRoot> rows = await ReadEntityRowsAsync(context.Set<TRoot>(), sql, parameters, cancellationToken).ConfigureAwait(false);
        return [.. rows.Cast<TSource>()];
    }

    /// <summary>
    /// Runs the captured SQL through an entity type's <see cref="DbSet{TEntity}"/>.
    /// </summary>
    /// <typeparam name="TEntity">The entity type.</typeparam>
    /// <param name="entitySet">The entity type's <see cref="DbSet{TEntity}"/>.</param>
    /// <param name="sql">The captured SQL, with its braces escaped.</param>
    /// <param name="parameters">The captured parameters.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>The rows.</returns>
    private static Task<List<TEntity>> ReadEntityRowsAsync<TEntity>(DbSet<TEntity> entitySet, string sql, object[] parameters, CancellationToken cancellationToken)
        where TEntity : class
    {
        // The query filters were applied when the rows were chosen (they're in the captured SQL). Applying them again would test the changed
        // rows, and wrap the SQL in a subquery, which a statement with RETURNING / OUTPUT can't be. Auto included navigations (AutoInclude)
        // would also wrap it, to join the related rows, so they're left out too: RETURNING / OUTPUT only gives the table's own columns.
        return entitySet
            .FromSqlRaw(sql, parameters)
            .IgnoreQueryFilters()
            .IgnoreAutoIncludes()
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Gets the <see cref="DbSet{TEntity}"/> of the entity type a query is on.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">The query.</param>
    /// <param name="context">The query's <see cref="DbContext"/>.</param>
    /// <returns>The <see cref="DbSet{TEntity}"/>.</returns>
    /// <exception cref="InvalidOperationException"><typeparamref name="TSource"/> is a shared type and its entity type can't be found in <paramref name="source"/>.</exception>
    private static DbSet<TSource> GetEntitySet<TSource>(IQueryable<TSource> source, DbContext context)
        where TSource : class
    {
        if (context.Model.FindEntityType(typeof(TSource)) is not null)
        {
            return context.Set<TSource>();
        }

        // A shared type entity (e.g. a property bag) has a name as well as a type, which is only known from the query's root.
        string entityTypeName = EntityQueryRootFinder.FindEntityTypeName(source.Expression, typeof(TSource))
            ?? throw new InvalidOperationException($"The entity type of {typeof(TSource).Name} could not be found in the query.");

        return context.Set<TSource>(entityTypeName);
    }

    /// <summary>
    /// Throws an exception if the <paramref name="source"/> has table hints.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">The query to check.</param>
    /// <param name="context">The query's <see cref="DbContext"/>, used to check the database type.</param>
    /// <param name="methodName">The name of the calling method, used in the exception message.</param>
    /// <exception cref="NotSupportedException">The database is SQL Server and <paramref name="source"/> has table hints.</exception>
    private static void ThrowIfTableHintsPresent<TSource>(IQueryable<TSource> source, DbContext context, string methodName)
        where TSource : class
    {
        if (context.Database.GetDatabaseType() == DatabaseTypes.SqlServer && HasTableHintsVisitor.HasTableHints(source))
        {
            throw new NotSupportedException($"{methodName} does not support queries with table hints on SQL Server.");
        }
    }

    /// <summary>
    /// Throws an exception if the rows of the entity type of <paramref name="source"/> can't be read back from the SQL that changed them.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">The query to check.</param>
    /// <param name="context">The query's <see cref="DbContext"/>.</param>
    /// <param name="methodName">The name of the calling method, used in the exception message.</param>
    /// <exception cref="NotSupportedException">The entity type (or a type derived from it) has an owned type, or the entity type is in an inheritance hierarchy mapped with TPT or TPC.</exception>
    private static void ThrowIfEntityTypeNotSupported<TSource>(IQueryable<TSource> source, DbContext context, string methodName)
        where TSource : class
    {
        IEntityType? rootType = FindEntityType(source, context)?.GetRootType();

        if (rootType is null)
        {
            return;
        }

        // EF Core reads an owned type with a join (to its own table, or to the same table), so it would wrap the captured SQL in a subquery,
        // which a statement with RETURNING / OUTPUT can't be. The whole hierarchy is checked, as a derived type's rows are read through its root type.
        INavigation? ownedNavigation = rootType
            .GetDerivedTypesInclusive()
            .SelectMany(type => type.GetDeclaredNavigations())
            .FirstOrDefault(navigation => navigation.TargetEntityType.IsOwned());

        if (ownedNavigation is not null)
        {
            throw new NotSupportedException($"{methodName} does not support entity types with owned types ({ownedNavigation.DeclaringEntityType.DisplayName()}.{ownedNavigation.Name}).");
        }

        // The rows are read with FromSqlRaw, which EF Core refuses for an inheritance hierarchy without a discriminator (TPT and TPC). With TPT
        // the RETURNING / OUTPUT clause would only give the columns of one of the type's tables anyway.
        if (rootType.FindDiscriminatorProperty() is null && rootType.GetDirectlyDerivedTypes().Any())
        {
            throw new NotSupportedException($"{methodName} does not support entity types in an inheritance hierarchy mapped with TPT or TPC ({rootType.DisplayName()}).");
        }
    }

    /// <summary>
    /// Throws an exception if a <c>Where</c> of an upsert's query tests the type of the entity (<c>is</c>, <c>as</c>, a cast or <c>GetType()</c>)
    /// against a type that not every <typeparamref name="TSource"/> is.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">The upsert's query.</param>
    /// <param name="methodName">The name of the calling method, used in the exception message.</param>
    /// <exception cref="InvalidOperationException">A <c>Where</c> tests the type of the entity.</exception>
    private static void ThrowIfWhereTestsEntityType<TSource>(IQueryable<TSource> source, string methodName)
        where TSource : class
    {
        // The insert removes the Where, so it inserts a row of TSource. If the Where only matches a derived type (e.g.
        // Set<Animal>().Where(a => a is Dog && a.Name == "Rex")), the update never finds the row inserted, and every call inserts another one.
        // OfType<Dog>() makes the query a query on Dog, so the insert inserts a Dog. Only the Where chain on the query itself is checked, as
        // that's what the insert removes.
        Expression? expression = source.Expression;

        while (expression is MethodCallExpression call)
        {
            if (call.Method.Name == nameof(Queryable.Where)
                && call.Method.DeclaringType == typeof(Queryable)
                && StripQuotes(call.Arguments[1]) is LambdaExpression { Parameters: [ParameterExpression parameter] } predicate
                && EntityTypeTestFinder.Find(predicate.Body, parameter, typeof(TSource)) is { } testedType)
            {
                throw new InvalidOperationException($"{methodName} doesn't support a Where that tests the type of the entity ({testedType.Name}), as it would insert a row of type {typeof(TSource).Name}, which the update wouldn't find. Use OfType<{testedType.Name}>() to upsert a row of type {testedType.Name}.");
            }

            expression = call.Arguments.Count > 0 ? call.Arguments[0] : null;
        }
    }

    /// <summary>
    /// Removes the quotes around a lambda passed to a <see cref="Queryable"/> method.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns>The expression without its quotes.</returns>
    private static Expression StripQuotes(Expression expression)
    {
        while (expression.NodeType == ExpressionType.Quote)
        {
            expression = ((UnaryExpression)expression).Operand;
        }

        return expression;
    }

    /// <summary>
    /// Gets the name of the entity type of an insert's query, which tells the custom query generator the entity type of the row being inserted.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">The query.</param>
    /// <param name="context">The query's <see cref="DbContext"/>.</param>
    /// <param name="methodName">The name of the calling method, used in the exception message.</param>
    /// <returns>The entity type's name.</returns>
    /// <exception cref="InvalidOperationException"><typeparamref name="TSource"/> is not an entity type in the model, or the entity type is abstract.</exception>
    /// <exception cref="NotSupportedException">EF Core reads the entity type from more than one table.</exception>
    private static string GetInsertEntityTypeName<TSource>(IQueryable<TSource> source, DbContext context, string methodName)
        where TSource : class
    {
        IEntityType entityType = FindEntityType(source, context)
            ?? throw new InvalidOperationException($"{typeof(TSource).Name} is not an entity type in the model.");

        // EF Core can't create an instance of an abstract type, so a row of one couldn't be read back.
        if (entityType.IsAbstract())
        {
            throw new InvalidOperationException($"{methodName} can't insert a row of {entityType.DisplayName()}, as it's an abstract type.");
        }

        // The INSERT is written from the query on the entity type, which must be a query on one table. EF Core reads a type from every table
        // its rows or its derived types' rows are in: with TPT inheritance it joins the tables (a derived type's row is in its own table and
        // its base types'), and for a TPC type with derived types it combines their tables with UNION ALL. The generator would reject the query
        // as "more than the table", or EF Core would fail to translate it, so it's checked here, with a clear message, and so that the
        // upserts fail whatever the data (their update can work on these types). A TPC type without derived types has one table.
        List<string> tableNames = [.. entityType
            .GetDerivedTypesInclusive()
            .SelectMany(type => type.GetTableMappings())
            .Select(mapping => mapping.Table.SchemaQualifiedName)
            .Distinct()];

        if (tableNames.Count > 1)
        {
            throw new NotSupportedException($"{methodName} does not support {entityType.DisplayName()}, as EF Core reads it from more than one table ({string.Join(", ", tableNames)}), and a row can only be inserted from a query on one table. This is the case for an inheritance hierarchy mapped with TPT, and for a type with derived types mapped with TPC.");
        }

        return entityType.Name;
    }

    /// <summary>
    /// Find the entity type of a query, including a shared type entity type (found from the query root).
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">The query.</param>
    /// <param name="context">The query's <see cref="DbContext"/>.</param>
    /// <returns>The entity type, or <see langword="null"/> if it can't be found.</returns>
    private static IEntityType? FindEntityType<TSource>(IQueryable<TSource> source, DbContext context)
        where TSource : class
    {
        return context.Model.FindEntityType(typeof(TSource))
            ?? (EntityQueryRootFinder.FindEntityTypeName(source.Expression, typeof(TSource)) is { } entityTypeName
                ? context.Model.FindEntityType(entityTypeName)
                : null);
    }

    /// <summary>
    /// Gets the <see cref="ExecuteUpdateState"/> for a context.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="methodName">The name of the calling method, used in the exception message.</param>
    /// <returns>The <see cref="ExecuteUpdateState"/>.</returns>
    /// <exception cref="InvalidOperationException">The database provider is not relational, <see cref="UseExecuteUpdateExtensions"/> was not called when configuring the DbContext, another extension library has replaced its query generator, or another ExecuteUpdate call is in progress on the DbContext.</exception>
    [SuppressMessage("Usage", "EF1001:Internal EF Core API usage.", Justification = "We need to know if EF Core's default query generator factory is installed.")]
    private static ExecuteUpdateState GetExecuteUpdateState(DbContext context, string methodName)
    {
        context.Database.ThrowIfNonRelationalDatabase();

        // The custom SQL is written by the custom query generator. The generator is installed by UseExecuteUpdateExtensions (and also by
        // UseTableHintExtensions) so check for the generator itself rather than the Use method. We check for the SqlServerQuerySqlGeneratorFactory
        // / SqliteQuerySqlGeneratorFactory by type rather than using "is" as most custom query generator factories use it.
        IQuerySqlGeneratorFactory factory = context.GetService<IQuerySqlGeneratorFactory>();

        if (factory is not (SqlServerCustomQueryGeneratorFactory or SqliteCustomQueryGeneratorFactory))
        {
            Type factoryType = factory.GetType();

            string message = factoryType == typeof(SqlServerQuerySqlGeneratorFactory) || factoryType == typeof(SqliteQuerySqlGeneratorFactory)
                ? $"{nameof(UseExecuteUpdateExtensions)} must be called when configuring the DbContext, before using {methodName}."
                : $"{methodName} cannot be used because another extension library has replaced the query generator (IQuerySqlGeneratorFactory) that {nameof(UseExecuteUpdateExtensions)} installs.";

            throw new InvalidOperationException(message);
        }

        ExecuteUpdateState state = context.GetInfrastructure().GetService<ExecuteUpdateState>()
            ?? throw new InvalidOperationException($"{nameof(UseExecuteUpdateExtensions)} must be called when configuring the DbContext, before using {methodName}.");

        if (state.QueryType != QueryType.Unknown)
        {
            throw new InvalidOperationException("Another ExecuteUpdate call is already in progress on this DbContext.");
        }

        return state;
    }

    /// <summary>
    /// Run an operation in a transaction: the context's own transaction if it has one, otherwise a new one that is committed when the operation succeeds.
    /// </summary>
    /// <typeparam name="TResult">The type of the operation's result.</typeparam>
    /// <param name="context">The <see cref="DbContext"/> to run the operation on.</param>
    /// <param name="operation">The operation to run. It may be run more than once, so it must not change any state outside the database.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>The result of the operation.</returns>
    private static async Task<TResult> ExecuteInTransactionAsync<TResult>(DbContext context, Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken)
    {
        // The caller owns the transaction, and so retrying it if they use a retrying execution strategy, so just run in it. This includes a
        // System.Transactions transaction: an ambient one (TransactionScope) or one the connection was enlisted in with EnlistTransaction. Neither
        // sets CurrentTransaction, but EF Core won't begin a new transaction while the connection is in one.
        if (context.Database.CurrentTransaction is not null
            || context.Database.GetEnlistedTransaction() is not null
            || Transaction.Current is not null)
        {
            return await operation(cancellationToken).ConfigureAwait(false);
        }

        // Begin the transaction inside the context's execution strategy. A retrying strategy (e.g. EnableRetryOnFailure) throws if a transaction is
        // begun outside it, as it can't retry part of a transaction. Inside it, a transient error runs the whole operation again in a new transaction.
        // A strategy that doesn't retry runs the operation once.
        return await context.Database
            .CreateExecutionStrategy()
            .ExecuteAsync(
                (Context: context, Operation: operation),
                static async (state, cancellationToken) =>
                {
                    // Disposing the transaction without committing it rolls it back, so a failed attempt leaves nothing behind.
                    await using IDbContextTransaction transaction = await state.Context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

                    TResult result = await state.Operation(cancellationToken).ConfigureAwait(false);

                    // Once the operation has finished, the commit isn't cancelled, so its result is always returned with its changes
                    // committed. A cancellation during the commit could leave them committed but report the operation as cancelled.
                    await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);

                    return result;
                },
                cancellationToken)
            .ConfigureAwait(false);
    }

    #endregion private methods

    #region private RemoveWhereClauseVisitor class

    /// <summary>
    /// Remove the Where clause from a query.
    /// </summary>
    private sealed class RemoveWhereClauseVisitor : ExpressionVisitor
    {
        #region public methods

        /// <summary>
        /// Remove the where clause from a query.
        /// </summary>
        /// <typeparam name="T">The type of the elements of <paramref name="query" />.</typeparam>
        /// <param name="query">The <see cref="IQueryable{T}"/> to modify.</param>
        /// <returns>The query with the where clause removed.</returns>
        public static IQueryable<T> Remove<T>(IQueryable<T> query)
        {
            IQueryable<T> modifiedQuery = query.Provider.CreateQuery<T>(new RemoveWhereClauseVisitor().Visit(query.Expression));
            return modifiedQuery;
        }

        #endregion public methods

        #region protected methods

        /// <inheritdoc/>
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            // Visit the Where's source too, so every Where in a chain (Where(Where(source, a), b)) is removed, not just the last one.
            Expression expression = node.Method.Name == nameof(Enumerable.Where) && node.Method.DeclaringType == typeof(Queryable)
                ? this.Visit(node.Arguments[0])
                : base.VisitMethodCall(node);

            return expression;
        }

        #endregion protected methods
    }

    #endregion private RemoveWhereClauseVisitor class

    #region private EntityQueryRootFinder class

    /// <summary>
    /// Finds the entity type of a query's root.
    /// </summary>
    private sealed class EntityQueryRootFinder : ExpressionVisitor
    {
        #region private fields

        /// <summary>
        /// The CLR type of the entity type to find.
        /// </summary>
        private readonly Type _clrType;

        /// <summary>
        /// The name of the first entity type found, or <see langword="null"/> if none has been found.
        /// </summary>
        private string? _entityTypeName;

        #endregion private fields

        #region private constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="EntityQueryRootFinder"/> class.
        /// </summary>
        /// <param name="clrType">The CLR type of the entity type to find.</param>
        private EntityQueryRootFinder(Type clrType)
        {
            this._clrType = clrType;
        }

        #endregion private constructors

        #region public methods

        /// <summary>
        /// Finds the name of the first entity type with a CLR type of <paramref name="clrType"/> that a query reads from.
        /// </summary>
        /// <param name="expression">The query's expression.</param>
        /// <param name="clrType">The CLR type of the entity type.</param>
        /// <returns>The entity type's name, or <see langword="null"/> if none was found.</returns>
        public static string? FindEntityTypeName(Expression expression, Type clrType)
        {
            EntityQueryRootFinder finder = new(clrType);
            finder.Visit(expression);
            return finder._entityTypeName;
        }

        #endregion public methods

        #region protected methods

        /// <inheritdoc/>
        protected override Expression VisitExtension(Expression node)
        {
            if (this._entityTypeName is null && node is EntityQueryRootExpression root && root.EntityType.ClrType == this._clrType)
            {
                this._entityTypeName = root.EntityType.Name;
                return node;
            }

            return base.VisitExtension(node);
        }

        #endregion protected methods
    }

    #endregion private EntityQueryRootFinder class

    #region private HasTableHintsVisitor class

    /// <summary>
    /// Check to see if a query has table hints.
    /// </summary>
    private sealed class HasTableHintsVisitor : ExpressionVisitor
    {
        #region private fields

        /// <summary>
        /// Set to <see langword="true"/> when a table hints tag is found.
        /// </summary>
        private bool _hasTableHints;

        #endregion private fields

        #region public methods

        /// <summary>
        /// Check if a query has table hints.
        /// </summary>
        /// <typeparam name="T">The type of the elements of <paramref name="query" />.</typeparam>
        /// <param name="query">The <see cref="IQueryable{T}"/> to check.</param>
        /// <returns><see langword="true"/> if the query has table hints; otherwise, <see langword="false"/>.</returns>
        public static bool HasTableHints<T>(IQueryable<T> query)
        {
            HasTableHintsVisitor visitor = new();
            visitor.Visit(query.Expression);
            return visitor._hasTableHints;
        }

        #endregion public methods

        #region protected methods

        /// <inheritdoc/>
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.Method.DeclaringType == typeof(EntityFrameworkQueryableExtensions)
                && node.Method.Name == nameof(EntityFrameworkQueryableExtensions.TagWith)
                && node.Arguments[1] is ConstantExpression { Value: string tag }
                && CustomTagExtensions.IsTableHintsTag(tag))
            {
                this._hasTableHints = true;
                return node;
            }

            return base.VisitMethodCall(node);
        }

        #endregion protected methods
    }

    #endregion private HasTableHintsVisitor class

    #region private EntityTypeTestFinder class

    /// <summary>
    /// Finds a test of an entity's type (<c>is</c>, <c>as</c>, a cast or <c>GetType()</c>) in a predicate.
    /// </summary>
    private sealed class EntityTypeTestFinder : ExpressionVisitor
    {
        #region private fields

        /// <summary>
        /// The predicate's parameter, the entity.
        /// </summary>
        private readonly ParameterExpression _parameter;

        /// <summary>
        /// The CLR type of the entity.
        /// </summary>
        private readonly Type _entityClrType;

        /// <summary>
        /// The first type tested for, or <see langword="null"/> if none has been found.
        /// </summary>
        private Type? _testedType;

        #endregion private fields

        #region private constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="EntityTypeTestFinder"/> class.
        /// </summary>
        /// <param name="parameter">The predicate's parameter, the entity.</param>
        /// <param name="entityClrType">The CLR type of the entity.</param>
        private EntityTypeTestFinder(ParameterExpression parameter, Type entityClrType)
        {
            this._parameter = parameter;
            this._entityClrType = entityClrType;
        }

        #endregion private constructors

        #region public methods

        /// <summary>
        /// Finds the first test of an entity's type against a type that not every entity of <paramref name="entityClrType"/> is.
        /// </summary>
        /// <param name="predicate">The predicate's body.</param>
        /// <param name="parameter">The predicate's parameter, the entity.</param>
        /// <param name="entityClrType">The CLR type of the entity.</param>
        /// <returns>The type tested for, or <see langword="null"/> if there's no such test.</returns>
        public static Type? Find(Expression predicate, ParameterExpression parameter, Type entityClrType)
        {
            EntityTypeTestFinder finder = new(parameter, entityClrType);
            finder.Visit(predicate);
            return finder._testedType;
        }

        #endregion public methods

        #region protected methods

        /// <inheritdoc/>
        protected override Expression VisitBinary(BinaryExpression node)
        {
            // e.GetType() == typeof(Dog). Only the entity's own type gives the same rows as the query without it.
            if (node.NodeType is ExpressionType.Equal or ExpressionType.NotEqual)
            {
                Type? comparedType = this.GetComparedType(node.Left, node.Right) ?? this.GetComparedType(node.Right, node.Left);

                if (comparedType is not null && comparedType != this._entityClrType)
                {
                    this.SetTestedType(comparedType);
                }
            }

            return base.VisitBinary(node);
        }

        /// <inheritdoc/>
        protected override Expression VisitTypeBinary(TypeBinaryExpression node)
        {
            // e is Dog.
            if (node.Expression == this._parameter)
            {
                this.SetTestedTypeIfNotEveryEntity(node.TypeOperand);
            }

            return base.VisitTypeBinary(node);
        }

        /// <inheritdoc/>
        protected override Expression VisitUnary(UnaryExpression node)
        {
            // e as Dog, or (Dog)e. A cast to a base type or an interface every entity has (e.g. (IEntity)e) doesn't test the type.
            if ((node.NodeType is ExpressionType.TypeAs or ExpressionType.Convert or ExpressionType.ConvertChecked) && node.Operand == this._parameter)
            {
                this.SetTestedTypeIfNotEveryEntity(node.Type);
            }

            return base.VisitUnary(node);
        }

        #endregion protected methods

        #region private methods

        /// <summary>
        /// Gets the type that the entity's <c>GetType()</c> is compared with.
        /// </summary>
        /// <param name="getTypeCall">The side of the comparison that may be the call to <c>GetType()</c>.</param>
        /// <param name="type">The other side of the comparison, which may be a type.</param>
        /// <returns>The type, or <see langword="null"/> if the comparison isn't of the entity's <c>GetType()</c> with a type.</returns>
        private Type? GetComparedType(Expression getTypeCall, Expression type)
        {
            return getTypeCall is MethodCallExpression { Method.Name: nameof(GetType), Arguments: [], Object: { } instance } && instance == this._parameter && type is ConstantExpression { Value: Type comparedType }
                ? comparedType
                : null;
        }

        /// <summary>
        /// Records a type tested for, if it's the first one found.
        /// </summary>
        /// <param name="type">The type.</param>
        private void SetTestedType(Type type)
        {
            this._testedType ??= type;
        }

        /// <summary>
        /// Records a type tested for, if not every entity is of that type and it's the first one found.
        /// </summary>
        /// <param name="type">The type.</param>
        private void SetTestedTypeIfNotEveryEntity(Type type)
        {
            if (!type.IsAssignableFrom(this._entityClrType))
            {
                this.SetTestedType(type);
            }
        }

        #endregion private methods
    }

    #endregion private EntityTypeTestFinder class
}
