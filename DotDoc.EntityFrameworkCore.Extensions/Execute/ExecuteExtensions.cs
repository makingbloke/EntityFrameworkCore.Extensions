// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using DotDoc.EntityFrameworkCore.Extensions.Utilities;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace DotDoc.EntityFrameworkCore.Extensions.Execute;

/// <summary>
/// Execute Extensions.
/// </summary>
public static class ExecuteExtensions
{
    #region public ExecuteInsert methods

    /// <summary>
    /// Executes an insert command.
    /// </summary>
    /// <typeparam name="T">The type returned by the insert.</typeparam>
    /// <param name="database">The <see cref="DatabaseFacade"/> for the context.</param>
    /// <param name="sql">The <see cref="FormattableString"/> representing a SQL query with parameters.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>The identity value (SQL Server) or rowid (SQLite) of the new row, or the default value of <typeparamref name="T"/> if no row was inserted (e.g. an <c>INSERT OR IGNORE</c> that hit a duplicate).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> or <paramref name="sql"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The SQL doesn't contain a statement, or has an unclosed quote, comment or bracket.</exception>
    /// <exception cref="InvalidCastException">The identity value or rowid can't be converted to <typeparamref name="T"/>.</exception>
    /// <exception cref="UnsupportedDatabaseTypeException">The database provider is not SQLite or SQL Server.</exception>
    /// <remarks>
    /// Only an identity column (SQL Server) or the rowid (SQLite, which is the value of an INTEGER PRIMARY KEY column) can be returned, not
    /// another kind of key such as a GUID. For an entity type in the model, ExecuteInsertGetRowAsync returns the whole row, whatever its key.
    /// For a key generated in code (e.g. with CreateGuid), pass it as a parameter and use ExecuteNonQueryAsync. Otherwise add RETURNING (SQLite)
    /// or OUTPUT INSERTED (SQL Server) to the SQL and use ExecuteScalarAsync or ExecuteQueryAsync.
    /// On SQLite, the value isn't reliable for an INSERT ... ON CONFLICT ... DO UPDATE that updates an existing row, or for an insert into a
    /// WITHOUT ROWID table, as SQLite doesn't change the rowid it reports, so the rowid of an earlier insert on the connection is returned.
    /// Use RETURNING with ExecuteScalarAsync for these.
    /// </remarks>
    public static async Task<T> ExecuteInsertAsync<T>(this DatabaseFacade database, FormattableString sql, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(sql);

        T id = await ExecuteMethods.ExecuteInsertAsync<T>(database, sql.Format, sql.GetArguments(), cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <summary>
    /// Executes an insert command.
    /// </summary>
    /// <typeparam name="T">The type returned by the insert.</typeparam>
    /// <param name="database">The <see cref="DatabaseFacade"/> for the context.</param>
    /// <param name="sql">The SQL query to execute.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <param name="parameters">Parameters to use with the SQL.</param>
    /// <returns>The identity value (SQL Server) or rowid (SQLite) of the new row, or the default value of <typeparamref name="T"/> if no row was inserted (e.g. an <c>INSERT OR IGNORE</c> that hit a duplicate).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/>, <paramref name="sql"/> or <paramref name="parameters"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The SQL is empty, doesn't contain a statement, or has an unclosed quote, comment or bracket.</exception>
    /// <exception cref="InvalidCastException">The identity value or rowid can't be converted to <typeparamref name="T"/>.</exception>
    /// <exception cref="UnsupportedDatabaseTypeException">The database provider is not SQLite or SQL Server.</exception>
    /// <remarks>
    /// Only an identity column (SQL Server) or the rowid (SQLite, which is the value of an INTEGER PRIMARY KEY column) can be returned, not
    /// another kind of key such as a GUID. For an entity type in the model, ExecuteInsertGetRowAsync returns the whole row, whatever its key.
    /// For a key generated in code (e.g. with CreateGuid), pass it as a parameter and use ExecuteNonQueryAsync. Otherwise add RETURNING (SQLite)
    /// or OUTPUT INSERTED (SQL Server) to the SQL and use ExecuteScalarAsync or ExecuteQueryAsync.
    /// On SQLite, the value isn't reliable for an INSERT ... ON CONFLICT ... DO UPDATE that updates an existing row, or for an insert into a
    /// WITHOUT ROWID table, as SQLite doesn't change the rowid it reports, so the rowid of an earlier insert on the connection is returned.
    /// Use RETURNING with ExecuteScalarAsync for these.
    /// </remarks>
    public static async Task<T> ExecuteInsertAsync<T>(this DatabaseFacade database, string sql, CancellationToken cancellationToken = default, params IEnumerable<object?> parameters)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrEmpty(sql);
        ArgumentNullException.ThrowIfNull(parameters);

        T id = await ExecuteMethods.ExecuteInsertAsync<T>(database, sql, parameters, cancellationToken).ConfigureAwait(false);
        return id;
    }

    #endregion public ExecuteInsert methods

    #region public ExecuteNonQuery methods

    /// <summary>
    /// Executes a non query.
    /// </summary>
    /// <param name="database">The <see cref="DatabaseFacade"/> for the context.</param>
    /// <param name="sql">The <see cref="FormattableString"/> representing a SQL query with parameters.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>The number of rows affected.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> or <paramref name="sql"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational.</exception>
    public static async Task<int> ExecuteNonQueryAsync(this DatabaseFacade database, FormattableString sql, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(sql);
        database.ThrowIfNonRelationalDatabase();

        int count = await ExecuteMethods.ExecuteNonQueryAsync(database, sql.Format, sql.GetArguments(), cancellationToken).ConfigureAwait(false);
        return count;
    }

    /// <summary>
    /// Executes a non query.
    /// </summary>
    /// <param name="database">The <see cref="DatabaseFacade"/> for the context.</param>
    /// <param name="sql">The SQL query to execute.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <param name="parameters">Parameters to use with the SQL.</param>
    /// <returns>The number of rows affected.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/>, <paramref name="sql"/> or <paramref name="parameters"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="sql"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational.</exception>
    public static async Task<int> ExecuteNonQueryAsync(this DatabaseFacade database, string sql, CancellationToken cancellationToken = default, params IEnumerable<object?> parameters)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrEmpty(sql);
        ArgumentNullException.ThrowIfNull(parameters);
        database.ThrowIfNonRelationalDatabase();

        int count = await ExecuteMethods.ExecuteNonQueryAsync(database, sql, parameters, cancellationToken).ConfigureAwait(false);
        return count;
    }

    #endregion public ExecuteNonQuery methods

    #region public ExecutePagedQuery methods

    /// <summary>
    /// Executes a query and returns the specified page of results.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of the source.</typeparam>
    /// <param name="database">The <see cref="DatabaseFacade"/> for the context.</param>
    /// <param name="sql">The <see cref="FormattableString"/> representing a SQL query with parameters.</param>
    /// <param name="page">Page number to return (starting at 0).</param>
    /// <param name="pageSize">Number of records per page.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>An instance of <see cref="PagedQueryResult{TSource}"/> containing the page data (If the page number is past the end of the table then it will become the last page).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> or <paramref name="sql"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The SQL is empty, contains more than one statement, or has an unclosed quote, comment or bracket.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="page"/> is negative, or <paramref name="pageSize"/> is zero or negative.</exception>
    /// <exception cref="NotSupportedException">The SQL is not a SELECT query, is already paged (e.g. it has a LIMIT or OFFSET clause), or uses a clause that can't be paged (SQL Server TOP, FOR XML, FOR JSON or FOR BROWSE).</exception>
    /// <exception cref="UnsupportedDatabaseTypeException">The database provider is not SQLite or SQL Server.</exception>
    /// <remarks>
    /// On SQL Server, if the select list (the first one, for a set operation) contains <c>*</c> or <c>table.*</c>, every other column must have a
    /// name (e.g. <c>COUNT(*) OVER () AS Total</c>), as the rows are counted by selecting from the query, and SQL Server needs every column it
    /// selects from to have a name.
    /// Also on SQL Server, at most one column can be left without a name, as SQL Server gives every unnamed column the same empty name, and EF Core
    /// can't read a result with two columns of the same name.
    /// </remarks>
    public static async Task<PagedQueryResult<TSource>> ExecutePagedQueryAsync<TSource>(this DatabaseFacade database, FormattableString sql, long page, long pageSize, CancellationToken cancellationToken = default)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentOutOfRangeException.ThrowIfNegative(page);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);

        PagedQueryResult<TSource> pageResult = await ExecuteMethods.ExecutePagedQueryAsync<TSource>(database, sql.Format, sql.GetArguments(), page, pageSize, cancellationToken).ConfigureAwait(false);
        return pageResult;
    }

    /// <summary>
    /// Executes a query and returns the specified page of results.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of the source.</typeparam>
    /// <param name="database">The <see cref="DatabaseFacade"/> for the context.</param>
    /// <param name="sql">The SQL query to execute.</param>
    /// <param name="page">Page number to return (starting at 0).</param>
    /// <param name="pageSize">Number of records per page.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <param name="parameters">Parameters to use with the SQL.</param>
    /// <returns>An instance of <see cref="PagedQueryResult{TSource}"/> containing the page data (If the page number is past the end of the table then it will become the last page).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/>, <paramref name="sql"/> or <paramref name="parameters"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The SQL is empty, contains more than one statement, or has an unclosed quote, comment or bracket.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="page"/> is negative, or <paramref name="pageSize"/> is zero or negative.</exception>
    /// <exception cref="NotSupportedException">The SQL is not a SELECT query, is already paged (e.g. it has a LIMIT or OFFSET clause), or uses a clause that can't be paged (SQL Server TOP, FOR XML, FOR JSON or FOR BROWSE).</exception>
    /// <exception cref="UnsupportedDatabaseTypeException">The database provider is not SQLite or SQL Server.</exception>
    /// <remarks>
    /// On SQL Server, if the select list (the first one, for a set operation) contains <c>*</c> or <c>table.*</c>, every other column must have a
    /// name (e.g. <c>COUNT(*) OVER () AS Total</c>), as the rows are counted by selecting from the query, and SQL Server needs every column it
    /// selects from to have a name.
    /// Also on SQL Server, at most one column can be left without a name, as SQL Server gives every unnamed column the same empty name, and EF Core
    /// can't read a result with two columns of the same name.
    /// </remarks>
    public static async Task<PagedQueryResult<TSource>> ExecutePagedQueryAsync<TSource>(this DatabaseFacade database, string sql, long page, long pageSize, CancellationToken cancellationToken = default, params IEnumerable<object?> parameters)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrEmpty(sql);
        ArgumentOutOfRangeException.ThrowIfNegative(page);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        ArgumentNullException.ThrowIfNull(parameters);

        PagedQueryResult<TSource> pageResult = await ExecuteMethods.ExecutePagedQueryAsync<TSource>(database, sql, parameters, page, pageSize, cancellationToken).ConfigureAwait(false);
        return pageResult;
    }

    #endregion public ExecutePagedQuery methods

    #region public ExecuteQuery methods

    /// <summary>
    /// Executes a query.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of the source.</typeparam>
    /// <param name="database">The <see cref="DatabaseFacade"/> for the context.</param>
    /// <param name="sql">The <see cref="FormattableString"/> representing a SQL query with parameters.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>A <see cref="IList{TSource}"/> containing the results of the query.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> or <paramref name="sql"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational.</exception>
    public static async Task<IList<TSource>> ExecuteQueryAsync<TSource>(this DatabaseFacade database, FormattableString sql, CancellationToken cancellationToken = default)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(sql);
        database.ThrowIfNonRelationalDatabase();

        IList<TSource> results = await ExecuteMethods.ExecuteQueryAsync<TSource>(database, sql.Format, sql.GetArguments(), cancellationToken).ConfigureAwait(false);
        return results;
    }

    /// <summary>
    /// Executes a query.
    /// </summary>
    /// <typeparam name="TSource">The type of the elements of the source.</typeparam>
    /// <param name="database">The <see cref="DatabaseFacade"/> for the context.</param>
    /// <param name="sql">The SQL query to execute.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <param name="parameters">Parameters to use with the SQL.</param>
    /// <returns>A <see cref="IList{TSource}"/> containing the results of the query.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/>, <paramref name="sql"/> or <paramref name="parameters"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="sql"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational.</exception>
    public static async Task<IList<TSource>> ExecuteQueryAsync<TSource>(this DatabaseFacade database, string sql, CancellationToken cancellationToken = default, params IEnumerable<object?> parameters)
        where TSource : class
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrEmpty(sql);
        ArgumentNullException.ThrowIfNull(parameters);
        database.ThrowIfNonRelationalDatabase();

        IList<TSource> results = await ExecuteMethods.ExecuteQueryAsync<TSource>(database, sql, parameters, cancellationToken).ConfigureAwait(false);
        return results;
    }

    #endregion public ExecuteQuery methods

    #region public ExecuteScalar methods

    /// <summary>
    /// Executes a query with a single scalar result.
    /// </summary>
    /// <typeparam name="T">The type of result returned by the query.</typeparam>
    /// <param name="database">The <see cref="DatabaseFacade"/> for the context.</param>
    /// <param name="sql">The <see cref="FormattableString"/> representing a SQL query with parameters.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>The result of the query, or the default value of <typeparamref name="T"/> if it returned a database NULL or no rows.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> or <paramref name="sql"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational.</exception>
    /// <exception cref="InvalidCastException">The result can't be converted to <typeparamref name="T"/>.</exception>
    /// <exception cref="FormatException">The result is text that isn't in a format <typeparamref name="T"/> can be read from.</exception>
    /// <remarks>
    /// The parameters and the result are mapped with the model, as EF Core maps them, so model-wide configuration (DefaultTypeMapping in
    /// ConfigureConventions) applies to both. The result can be a number, string, bool, decimal, DateTime, DateTimeOffset, DateOnly, TimeOnly,
    /// TimeSpan, Guid or enum (including SQLite, which returns some of these as text), or any type with a value converter set with DefaultTypeMapping.
    /// </remarks>
    public static async Task<T> ExecuteScalarAsync<T>(this DatabaseFacade database, FormattableString sql, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(sql);
        database.ThrowIfNonRelationalDatabase();

        T result = (await ExecuteMethods.ExecuteScalarAsync<T>(database, sql.Format, sql.GetArguments(), cancellationToken).ConfigureAwait(false))!;
        return result;
    }

    /// <summary>
    /// Executes a query with a single scalar result.
    /// </summary>
    /// <typeparam name="T">The type of result returned by the query.</typeparam>
    /// <param name="database">The <see cref="DatabaseFacade"/> for the context.</param>
    /// <param name="sql">The SQL query to execute.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <param name="parameters">Parameters to use with the SQL.</param>
    /// <returns>The result of the query, or the default value of <typeparamref name="T"/> if it returned a database NULL or no rows.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/>, <paramref name="sql"/> or <paramref name="parameters"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="sql"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">The database provider is not relational.</exception>
    /// <exception cref="InvalidCastException">The result can't be converted to <typeparamref name="T"/>.</exception>
    /// <exception cref="FormatException">The result is text that isn't in a format <typeparamref name="T"/> can be read from.</exception>
    /// <remarks>
    /// The parameters and the result are mapped with the model, as EF Core maps them, so model-wide configuration (DefaultTypeMapping in
    /// ConfigureConventions) applies to both. The result can be a number, string, bool, decimal, DateTime, DateTimeOffset, DateOnly, TimeOnly,
    /// TimeSpan, Guid or enum (including SQLite, which returns some of these as text), or any type with a value converter set with DefaultTypeMapping.
    /// </remarks>
    public static async Task<T> ExecuteScalarAsync<T>(this DatabaseFacade database, string sql, CancellationToken cancellationToken = default, params IEnumerable<object?> parameters)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentException.ThrowIfNullOrEmpty(sql);
        ArgumentNullException.ThrowIfNull(parameters);
        database.ThrowIfNonRelationalDatabase();

        T result = await ExecuteMethods.ExecuteScalarAsync<T>(database, sql, parameters, cancellationToken).ConfigureAwait(false);
        return result;
    }

    #endregion public ExecuteScalar methods
}
