// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using System.Linq.Expressions;

namespace DotDoc.EntityFrameworkCore.Extensions.CustomQueryGenerators;

/// <summary>
/// Custom Query Generator Extensions.
/// </summary>
internal static class CustomQueryGeneratorExtensions
{
    #region public methods

    /// <summary>
    /// Use the Custom Query Generator.
    /// </summary>
    /// <param name="optionsBuilder">The builder being used to configure the context.</param>
    /// <returns>The same builder instance so multiple calls can be chained.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="optionsBuilder"/> is <see langword="null"/>.</exception>
    /// <exception cref="UnsupportedDatabaseTypeException">The database provider is not SQLite or SQL Server.</exception>
    public static DbContextOptionsBuilder UseCustomQueryGenerator(this DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);

        switch (optionsBuilder.Options.GetDatabaseType())
        {
            case DatabaseTypes.Sqlite:
                optionsBuilder.ReplaceService<IQuerySqlGeneratorFactory, SqliteCustomQueryGeneratorFactory>();
                break;

            case DatabaseTypes.SqlServer:
                optionsBuilder.ReplaceService<IQuerySqlGeneratorFactory, SqlServerCustomQueryGeneratorFactory>();
                break;

            default:
                throw new UnsupportedDatabaseTypeException(nameof(optionsBuilder));
        }

        return optionsBuilder;
    }

    /// <summary>
    /// Get the <see cref="IEntityType"/> with a given name from the entity types that a table expression is mapped to.
    /// </summary>
    /// <param name="tableExpression">The table expression.</param>
    /// <param name="entityTypeName">The name of the entity type, or <see langword="null"/> for the first entity type mapped to the table.</param>
    /// <returns>The <see cref="IEntityType"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tableExpression"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The entity type is not mapped to the table.</exception>
    public static IEntityType GetEntityType(this TableExpression tableExpression, string? entityTypeName = null)
    {
        ArgumentNullException.ThrowIfNull(tableExpression);

        if (entityTypeName is null)
        {
            return tableExpression.Table.EntityTypeMappings.FirstOrDefault()?.TypeBase as IEntityType
                ?? throw new InvalidOperationException($"No entity type is mapped to the table {tableExpression.Name}.");
        }

        // Every entity type in a table-per-hierarchy inheritance hierarchy is mapped to the same table.
        foreach (ITableMappingBase mapping in tableExpression.Table.EntityTypeMappings)
        {
            if (mapping.TypeBase is IEntityType entityType && entityType.Name == entityTypeName)
            {
                return entityType;
            }
        }

        throw new InvalidOperationException($"The entity type {entityTypeName} is not mapped to the table {tableExpression.Name}.");
    }

    /// <summary>
    /// Get a setter for the discriminator column of an insert, if the entity type has a discriminator and the insert's setters don't set it.
    /// </summary>
    /// <param name="updateExpression">The update expression the insert is generated from.</param>
    /// <param name="entityType">The entity type of the row being inserted.</param>
    /// <returns>The setter, or <see langword="null"/> if the entity type has no discriminator or the insert's setters already set it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="updateExpression"/> or <paramref name="entityType"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The discriminator is not mapped to a column of the table.</exception>
    public static ColumnValueSetter? GetDiscriminatorSetter(this UpdateExpression updateExpression, IEntityType entityType)
    {
        ArgumentNullException.ThrowIfNull(updateExpression);
        ArgumentNullException.ThrowIfNull(entityType);

        IProperty? discriminatorProperty = entityType.FindDiscriminatorProperty();

        if (discriminatorProperty is null)
        {
            return null;
        }

        string columnName = updateExpression.Table.Table.FindColumn(discriminatorProperty)?.Name
            ?? throw new InvalidOperationException($"The discriminator {discriminatorProperty.Name} is not mapped to a column of the table {updateExpression.Table.Name}.");

        // The discriminator is decided by the entity type, so EF Core's own inserts (SaveChanges) always write it, usually to a shadow property
        // the caller wouldn't think to set. A value the caller did set is kept.
        if (updateExpression.ColumnValueSetters.Any(setter => setter.Column.Name == columnName))
        {
            return null;
        }

        RelationalTypeMapping typeMapping = discriminatorProperty.GetRelationalTypeMapping();

        return new ColumnValueSetter(
            new ColumnExpression(columnName, updateExpression.Table.Alias, discriminatorProperty.ClrType, typeMapping, nullable: false),
            new SqlConstantExpression(entityType.GetDiscriminatorValue(), discriminatorProperty.ClrType, typeMapping));
    }

    /// <summary>
    /// Check if the predicate of an insert's query is the filter on the discriminator column that EF Core adds to a query on a derived type in a
    /// table-per-hierarchy inheritance hierarchy: a test for exactly the discriminator values of the entity type and the types derived from it.
    /// </summary>
    /// <param name="updateExpression">The update expression the insert is generated from.</param>
    /// <param name="entityType">The entity type of the row being inserted.</param>
    /// <returns><see langword="true"/> if the predicate is the entity type's discriminator filter, otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="updateExpression"/> or <paramref name="entityType"/> is <see langword="null"/>.</exception>
    public static bool IsDiscriminatorFilter(this UpdateExpression updateExpression, IEntityType entityType)
    {
        ArgumentNullException.ThrowIfNull(updateExpression);
        ArgumentNullException.ThrowIfNull(entityType);

        IProperty? discriminatorProperty = entityType.FindDiscriminatorProperty();
        string? columnName = discriminatorProperty is null
            ? null
            : updateExpression.Table.Table.FindColumn(discriminatorProperty)?.Name;

        if (columnName is null)
        {
            return false;
        }

        // EF Core tests the values of the type's concrete types (itself and the types derived from it): one with =, more than one with IN. The
        // values are compared with them, as the caller's own Where on the discriminator (e.g. Set<Animal>().Where(a => a is Dog)) gives the same
        // SQL, and would be ignored, inserting a row of the entity type rather than of the type it tested for.
        IReadOnlyList<SqlExpression>? values = updateExpression.SelectExpression.Predicate switch
        {
            SqlBinaryExpression { OperatorType: ExpressionType.Equal, Left: ColumnExpression column, Right: SqlConstantExpression value }
                when IsTableColumn(column, updateExpression.Table, columnName) => [value],

            InExpression { Item: ColumnExpression column, Values: { } inValues }
                when IsTableColumn(column, updateExpression.Table, columnName) => inValues,

            _ => null,
        };

        if (values is null || !values.All(value => value is SqlConstantExpression))
        {
            return false;
        }

        HashSet<object?> expectedValues = [.. entityType.GetConcreteDerivedTypesInclusive().Select(type => type.GetDiscriminatorValue())];

        return expectedValues.SetEquals(values.Cast<SqlConstantExpression>().Select(value => value.Value));
    }

    /// <summary>
    /// Throws an <see cref="InvalidOperationException"/> if the value of one of an insert's setters reads a column of the table being inserted into.
    /// </summary>
    /// <param name="updateExpression">The update expression the insert is generated from.</param>
    /// <param name="methodName">The name of the extension method being called, used in the exception message.</param>
    /// <exception cref="ArgumentNullException"><paramref name="updateExpression"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">A setter's value reads a column of the table being inserted into.</exception>
    public static void ThrowIfInsertValueReadsColumn(this UpdateExpression updateExpression, string methodName)
    {
        ArgumentNullException.ThrowIfNull(updateExpression);

        // The insert is written as INSERT ... VALUES, which has no row, so a value that reads a column of the table (e.g. x => x.Value + 1, or a
        // subquery correlated with the row) would be written with the table's alias, which the database rejects ("no such column" on SQLite).
        // EF Core gives every table in a query its own alias, so a subquery on the same table has a different one and isn't caught.
        foreach (ColumnValueSetter setter in updateExpression.ColumnValueSetters)
        {
            if (TableColumnFinder.Find(setter.Value, updateExpression.Table.Alias) is { } column)
            {
                throw new InvalidOperationException($"{methodName} cannot use a value that reads a column of the table being inserted into ({updateExpression.Table.Name}.{column.Name}), as an insert has no row to read it from. For an upsert, set the insert's values with insertSetPropertyCalls.");
            }
        }
    }

    /// <summary>
    /// Throws a <see cref="NotSupportedException"/> if a table is configured not to use the RETURNING (SQLite) / OUTPUT (SQL Server) clause,
    /// which the methods that return the rows they change need.
    /// </summary>
    /// <param name="table">The table being changed.</param>
    /// <param name="databaseType">The database type.</param>
    /// <param name="methodName">The name of the extension method being called, used in the exception message.</param>
    /// <exception cref="ArgumentNullException"><paramref name="table"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">No entity type is mapped to the table.</exception>
    /// <exception cref="NotSupportedException">The table is configured with <c>UseSqlReturningClause(false)</c> (SQLite) / <c>UseSqlOutputClause(false)</c> (SQL Server).</exception>
    public static void ThrowIfReturningClauseNotUsed(this ITableBase table, string? databaseType, string methodName)
    {
        ArgumentNullException.ThrowIfNull(table);

        // The setting is read from the first entity type mapped to the table (as GetEntityType without a name), so the generators and the
        // upsert's own check, which starts from the entity type's table, agree for a table shared by several entity types.
        IEntityType entityType = table.EntityTypeMappings.FirstOrDefault()?.TypeBase as IEntityType
            ?? throw new InvalidOperationException($"No entity type is mapped to the table {table.Name}.");

        if (databaseType == DatabaseTypes.Sqlite && !entityType.IsSqlReturningClauseUsed())
        {
            throw new NotSupportedException($"{methodName} requires the RETURNING clause, but the table {table.Name} is configured with UseSqlReturningClause(false).");
        }

        if (databaseType == DatabaseTypes.SqlServer && !entityType.IsSqlOutputClauseUsed())
        {
            throw new NotSupportedException($"{methodName} requires the OUTPUT clause, but the table {table.Name} is configured with UseSqlOutputClause(false).");
        }
    }

    #endregion public methods

    #region private methods

    /// <summary>
    /// Check if a column expression is a column of a table expression.
    /// </summary>
    /// <param name="column">The column expression.</param>
    /// <param name="tableExpression">The table expression.</param>
    /// <param name="columnName">The column's name.</param>
    /// <returns><see langword="true"/> if the column expression is the column of the table expression, otherwise <see langword="false"/>.</returns>
    private static bool IsTableColumn(ColumnExpression column, TableExpression tableExpression, string columnName)
    {
        return column.Name == columnName && column.TableAlias == tableExpression.Alias;
    }

    #endregion private methods

    #region private TableColumnFinder class

    /// <summary>
    /// Finds a column of a table, by the table's alias, in a SQL expression.
    /// </summary>
    private sealed class TableColumnFinder : ExpressionVisitor
    {
        #region private fields

        /// <summary>
        /// The alias of the table whose columns are looked for.
        /// </summary>
        private readonly string _tableAlias;

        /// <summary>
        /// The first column of the table found, or <see langword="null"/> if none has been found.
        /// </summary>
        private ColumnExpression? _column;

        #endregion private fields

        #region private constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="TableColumnFinder"/> class.
        /// </summary>
        /// <param name="tableAlias">The alias of the table whose columns are looked for.</param>
        private TableColumnFinder(string tableAlias)
        {
            this._tableAlias = tableAlias;
        }

        #endregion private constructors

        #region public methods

        /// <summary>
        /// Finds the first column of a table in a SQL expression.
        /// </summary>
        /// <param name="expression">The SQL expression.</param>
        /// <param name="tableAlias">The alias of the table.</param>
        /// <returns>The column, or <see langword="null"/> if the expression doesn't read a column of the table.</returns>
        public static ColumnExpression? Find(Expression expression, string tableAlias)
        {
            TableColumnFinder finder = new(tableAlias);
            finder.Visit(expression);
            return finder._column;
        }

        #endregion public methods

        #region protected methods

        /// <inheritdoc/>
        protected override Expression VisitExtension(Expression node)
        {
            if (this._column is null && node is ColumnExpression column && column.TableAlias == this._tableAlias)
            {
                this._column = column;
                return node;
            }

            return base.VisitExtension(node);
        }

        #endregion protected methods
    }

    #endregion private TableColumnFinder class
}
