// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using System.Collections.Frozen;
using System.Reflection;

namespace DotDoc.EntityFrameworkCore.Extensions.CaseInsensitivity;

/// <summary>
/// SQLite NoCase Translator.
/// </summary>
/// <remarks>
/// Translates string methods on a SQLite column with the NOCASE collation, or on <c>EF.Functions.Collate(..., "NOCASE")</c>, to the nocase_*
/// functions registered by <see cref="SqliteNoCaseReplacementInterceptor"/>, so they ignore case as the collation does. Which collation
/// applies follows SQLite's rules for a comparison, with the string being searched as the left-hand operand, so the methods that search a
/// constant or parameter for a NOCASE column (e.g. <c>"abc".Contains(e.Name)</c>) are translated too.
/// Everything else follows SQLite too: only a column or an explicit COLLATE has a collation, so the result of a function (including Replace
/// and Trim), a concatenation, COALESCE, CASE or a subquery has none.
/// </remarks>
internal sealed class SqliteNoCaseTranslator : IMethodCallTranslator
{
    #region private fields

    /// <summary>
    /// The translation of each method the translator handles, keyed by the method, with where to find the expressions whose collation decides it.
    /// </summary>
    private static readonly FrozenDictionary<MethodInfo, MethodTranslation> Translations = new Dictionary<MethodInfo, MethodTranslation>
    {
        [GetMethod(typeof(string), nameof(string.Contains), [typeof(string)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateContains(column, arguments[0])),
        [GetMethod(typeof(string), nameof(string.Contains), [typeof(char)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateContains(column, arguments[0])),
        [GetMethod(typeof(string), nameof(string.EndsWith), [typeof(string)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateEndsWith(column, arguments[0])),
        [GetMethod(typeof(string), nameof(string.EndsWith), [typeof(char)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateEndsWith(column, arguments[0])),
        [GetMethod(typeof(string), nameof(string.IndexOf), [typeof(string)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateIndexOf(column, arguments[0])),
        [GetMethod(typeof(string), nameof(string.IndexOf), [typeof(char)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateIndexOf(column, arguments[0])),
        [GetMethod(typeof(string), nameof(string.IndexOf), [typeof(string), typeof(int)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateIndexOfWithStartIndex(column, arguments[0], arguments[1])),
        [GetMethod(typeof(string), nameof(string.IndexOf), [typeof(char), typeof(int)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateIndexOfWithStartIndex(column, arguments[0], arguments[1])),
        [GetMethod(typeof(DbFunctionsExtensions), nameof(DbFunctionsExtensions.Like), [typeof(DbFunctions), typeof(string), typeof(string)])] = new(1, 2, static (translator, _, arguments) => translator.TranslateLike(arguments)),
        [GetMethod(typeof(DbFunctionsExtensions), nameof(DbFunctionsExtensions.Like), [typeof(DbFunctions), typeof(string), typeof(string), typeof(string)])] = new(1, 2, static (translator, _, arguments) => translator.TranslateLike(arguments)),
        [GetMethod(typeof(string), nameof(string.Replace), [typeof(string), typeof(string)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateReplace(column, arguments[0], arguments[1])),
        [GetMethod(typeof(string), nameof(string.Replace), [typeof(char), typeof(char)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateReplace(column, arguments[0], arguments[1])),
        [GetMethod(typeof(string), nameof(string.StartsWith), [typeof(string)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateStartsWith(column, arguments[0])),
        [GetMethod(typeof(string), nameof(string.StartsWith), [typeof(char)])] = new(null, 0, static (translator, column, arguments) => translator.TranslateStartsWith(column, arguments[0])),
        [GetMethod(typeof(string), nameof(string.TrimEnd), [typeof(char)])] = new(null, null, static (translator, column, arguments) => translator.TranslateTrim(SqliteUnicodeFunctionNames.RTrimFunction, column, arguments)),
        [GetMethod(typeof(string), nameof(string.TrimEnd), [typeof(char[])])] = new(null, null, static (translator, column, arguments) => translator.TranslateTrim(SqliteUnicodeFunctionNames.RTrimFunction, column, arguments)),
        [GetMethod(typeof(string), nameof(string.Trim), [typeof(char)])] = new(null, null, static (translator, column, arguments) => translator.TranslateTrim(SqliteUnicodeFunctionNames.TrimFunction, column, arguments)),
        [GetMethod(typeof(string), nameof(string.Trim), [typeof(char[])])] = new(null, null, static (translator, column, arguments) => translator.TranslateTrim(SqliteUnicodeFunctionNames.TrimFunction, column, arguments)),
        [GetMethod(typeof(string), nameof(string.TrimStart), [typeof(char)])] = new(null, null, static (translator, column, arguments) => translator.TranslateTrim(SqliteUnicodeFunctionNames.LTrimFunction, column, arguments)),
        [GetMethod(typeof(string), nameof(string.TrimStart), [typeof(char[])])] = new(null, null, static (translator, column, arguments) => translator.TranslateTrim(SqliteUnicodeFunctionNames.LTrimFunction, column, arguments)),
    }.ToFrozenDictionary();

    /// <summary>
    /// The SQL expression factory.
    /// </summary>
    private readonly ISqlExpressionFactory _sqlExpressionFactory;

    /// <summary>
    /// The design-time model, which has the collations the runtime model leaves out.
    /// </summary>
    private readonly IDesignTimeModel _designTimeModel;

    #endregion private fields

    #region public constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteNoCaseTranslator"/> class.
    /// </summary>
    /// <param name="sqlExpressionFactory">The SQL expression factory.</param>
    /// <param name="designTimeModel">The design-time model.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sqlExpressionFactory"/> or <paramref name="designTimeModel"/> is <see langword="null"/>.</exception>
    public SqliteNoCaseTranslator(ISqlExpressionFactory sqlExpressionFactory, IDesignTimeModel designTimeModel)
    {
        ArgumentNullException.ThrowIfNull(sqlExpressionFactory);
        ArgumentNullException.ThrowIfNull(designTimeModel);

        this._sqlExpressionFactory = sqlExpressionFactory;
        this._designTimeModel = designTimeModel;
    }

    #endregion public constructors

    #region public methods

    /// <inheritdoc/>
    public SqlExpression? Translate(SqlExpression? instance, MethodInfo method, IReadOnlyList<SqlExpression> arguments, IDiagnosticsLogger<DbLoggerCategory.Query> logger)
    {
        if (Translations.TryGetValue(method, out MethodTranslation entry))
        {
            // Get the string being searched, either the argument at ColumnIndex (the match expression for EF.Functions.Like), or the instance
            // the method is called on.
            SqlExpression? column = entry.ColumnIndex.HasValue
                ? arguments[entry.ColumnIndex.Value]
                : instance;

            if (column is not null)
            {
                // The collation follows SQLite's rules for a comparison, with the string being searched as the left-hand operand and the string
                // being searched for as the right-hand one (see GetMethodCollation). So "abc".Contains(e.Name) ignores case if Name is NOCASE,
                // but e.Code.Contains(e.Name) doesn't if Code has no collation, as e.Code == e.Name doesn't.
                string? collation = this.GetMethodCollation(column, entry.ArgumentIndex.HasValue ? arguments[entry.ArgumentIndex.Value] : null);

                if (IsNoCaseCollation(collation))
                {
                    return entry.Translate(this, column, arguments);
                }
            }
        }

        return null;
    }

    #endregion public methods

    #region private methods

    /// <summary>
    /// Finds the design-time model's copy of an entity type or complex type.
    /// </summary>
    /// <param name="designTimeModel">The design-time model.</param>
    /// <param name="type">The entity type or complex type, from the runtime model.</param>
    /// <returns>The type in the design-time model, or <see langword="null"/> if it can't be found.</returns>
    private static ITypeBase? FindDesignTimeType(IModel designTimeModel, ITypeBase type)
    {
        // A complex type can't be found in the model by name, so it's found through the complex property that holds it, starting from the
        // entity type at the top (a complex type can contain other complex types).
        return type switch
        {
            IEntityType entityType => designTimeModel.FindEntityType(entityType.Name),
            IComplexType complexType => FindDesignTimeType(designTimeModel, complexType.ComplexProperty.DeclaringType)
                ?.FindComplexProperty(complexType.ComplexProperty.Name)
                ?.ComplexType,
            _ => null,
        };
    }

    /// <summary>
    /// Gets the <see cref="MethodInfo"/> for the method specified.
    /// </summary>
    /// <param name="classType">The type of the class that holds the method (passed as a parameter rather than a generic so we can look in static classes too).</param>
    /// <param name="name">The method name.</param>
    /// <param name="argumentTypes">The types of the method's arguments.</param>
    /// <returns>The method.</returns>
    private static MethodInfo GetMethod(Type classType, string name, Type[] argumentTypes)
    {
        return classType.GetMethod(name, argumentTypes)
            ?? throw new InvalidOperationException($"Method: {classType.Name}.{name}({string.Join(", ", argumentTypes.Select(type => type.Name))}) not found");
    }

    /// <summary>
    /// Infers the type mapping for the strings of a method from its operands, leaving out the characters.
    /// </summary>
    /// <param name="expressions">The method's operands: the string it's called on, and its arguments.</param>
    /// <returns>The type mapping of the first string operand that has one (usually a column), or <see langword="null"/> if none has one.</returns>
    private static RelationalTypeMapping? InferStringTypeMapping(params SqlExpression[] expressions)
    {
        // A char's type mapping describes a single character, so given to a string (e.g. "ABC" in "ABC".Contains(e.Grade), when the char
        // column is the only operand with a mapping), EF Core couldn't write the string as a literal ("String must be exactly one character
        // long"). The chars get their own default mapping (see ApplyArgumentTypeMapping).
        List<SqlExpression> strings = [.. expressions.Where(expression => expression.Type != typeof(char))];
        return ExpressionExtensions.InferTypeMapping(strings);
    }

    /// <summary>
    /// Determines whether a collation is NOCASE.
    /// </summary>
    /// <param name="collation">The collation, or <see langword="null"/> if it isn't known.</param>
    /// <returns><see langword="true"/> if <paramref name="collation"/> is NOCASE, otherwise <see langword="false"/>.</returns>
    private static bool IsNoCaseCollation(string? collation)
    {
        return string.Equals(collation, SqliteUnicodeFunctionNames.NoCaseCollation, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Translates <see cref="string.Contains(string)"/> or <see cref="string.Contains(char)"/>.
    /// </summary>
    /// <param name="instance">The string to search.</param>
    /// <param name="search">The string or character to find.</param>
    /// <returns>The translation.</returns>
    /// <remarks><c>nocase_instr(x, s) &gt; 0</c>, the same shape as EF Core's own translation with instr.</remarks>
    private SqlExpression TranslateContains(SqlExpression instance, SqlExpression search)
    {
        return this._sqlExpressionFactory.GreaterThan(this.NoCaseInstr(instance, search), this._sqlExpressionFactory.Constant(0));
    }

    /// <summary>
    /// Translates <see cref="string.EndsWith(string)"/> or <see cref="string.EndsWith(char)"/>.
    /// </summary>
    /// <param name="instance">The string to check.</param>
    /// <param name="suffix">The suffix.</param>
    /// <returns>The translation.</returns>
    /// <remarks>
    /// <c>nocase_endswith(x, s)</c>. EF Core's own translation can't be kept: for a constant or parameter it uses LIKE, which ignores the collation
    /// and only ignores the case of ASCII letters; for a column argument it compares <c>substr(x, ..., length(s))</c> with <c>s</c>, which uses the collation
    /// of <c>s</c>, and can cut the suffix in the wrong place when the match is a different length (é against e + a combining accent).
    /// nocase_endswith uses the culture-aware IsSuffix, which handles both and needs no LIKE escaping.
    /// </remarks>
    private SqlExpression TranslateEndsWith(SqlExpression instance, SqlExpression suffix)
    {
        return this.BoolFunction(SqliteUnicodeFunctionNames.NoCaseEndsWithFunction, instance, suffix);
    }

    /// <summary>
    /// Translates <see cref="string.IndexOf(string)"/> or <see cref="string.IndexOf(char)"/>.
    /// </summary>
    /// <param name="instance">The string to search.</param>
    /// <param name="search">The string or character to find.</param>
    /// <returns>The translation.</returns>
    /// <remarks><c>nocase_instr(x, s) - 1</c>, the same shape as EF Core's own translation with instr.</remarks>
    private SqlExpression TranslateIndexOf(SqlExpression instance, SqlExpression search)
    {
        return this._sqlExpressionFactory.Subtract(this.NoCaseInstr(instance, search), this._sqlExpressionFactory.Constant(1));
    }

    /// <summary>
    /// Translates <see cref="string.IndexOf(string, int)"/> or <see cref="string.IndexOf(char, int)"/>.
    /// </summary>
    /// <param name="instance">The string to search.</param>
    /// <param name="search">The string or character to find.</param>
    /// <param name="startIndex">The zero-based position to start the search from.</param>
    /// <returns>The translation.</returns>
    /// <remarks>
    /// <c>(nocase_instr(substr(x, start + 1), s) - 1) + start</c>, the same shape as EF Core's own translation with instr, so it gives the same results
    /// for every start index, including <c>start - 1</c> when there's no match. substr is SQLite's own.
    /// </remarks>
    private SqlExpression TranslateIndexOfWithStartIndex(SqlExpression instance, SqlExpression search, SqlExpression startIndex)
    {
        SqlExpression typedInstance = this.ApplyStringTypeMapping(instance, InferStringTypeMapping(instance, search));

        SqlExpression substring = this._sqlExpressionFactory.Function(
            SqliteUnicodeFunctionNames.SubstrFunction,
            [
                typedInstance,
                this._sqlExpressionFactory.Add(startIndex, this._sqlExpressionFactory.Constant(1)),
            ],
            nullable: true,
            argumentsPropagateNullability: [true, true],
            typeof(string),
            typedInstance.TypeMapping);

        return this._sqlExpressionFactory.Add(
            this._sqlExpressionFactory.Subtract(this.NoCaseInstr(substring, search), this._sqlExpressionFactory.Constant(1)),
            startIndex);
    }

    /// <summary>
    /// Translates <see cref="DbFunctionsExtensions.Like(DbFunctions, string, string)"/> or <see cref="DbFunctionsExtensions.Like(DbFunctions, string, string, string)"/>.
    /// </summary>
    /// <param name="arguments">The method's arguments: the <see cref="DbFunctions"/> instance, the match expression, the pattern and (optionally) the escape character.</param>
    /// <returns>The translation.</returns>
    /// <remarks>nocase_like takes the pattern first, as SQLite's like function does (<c>x LIKE p</c> is <c>like(p, x)</c>).</remarks>
    private SqlExpression TranslateLike(IReadOnlyList<SqlExpression> arguments)
    {
        SqlExpression match = arguments[1];
        RelationalTypeMapping? typeMapping = ExpressionExtensions.InferTypeMapping(match, arguments[2]);
        List<SqlExpression> functionArguments =
        [
            this._sqlExpressionFactory.ApplyTypeMapping(arguments[2], typeMapping),
            this._sqlExpressionFactory.ApplyTypeMapping(match, typeMapping),
        ];

        if (arguments.Count > 3)
        {
            functionArguments.Add(this._sqlExpressionFactory.ApplyTypeMapping(arguments[3], typeMapping));
        }

        SqlExpression function = this._sqlExpressionFactory.Function(
            SqliteUnicodeFunctionNames.NoCaseLikeFunction,
            functionArguments,
            nullable: true,
            argumentsPropagateNullability: functionArguments.Select(_ => true),
            typeof(bool));

        return this._sqlExpressionFactory.ApplyDefaultTypeMapping(function);
    }

    /// <summary>
    /// Translates <see cref="string.Replace(string, string)"/> or <see cref="string.Replace(char, char)"/>.
    /// </summary>
    /// <param name="instance">The string to search.</param>
    /// <param name="oldValue">The string or character to replace.</param>
    /// <param name="newValue">The replacement.</param>
    /// <returns>The translation.</returns>
    /// <remarks>
    /// <c>nocase_replace(x, a, b)</c>, the same shape as EF Core's own translation with replace. As in SQLite, the result has no collation.
    /// </remarks>
    private SqlExpression TranslateReplace(SqlExpression instance, SqlExpression oldValue, SqlExpression newValue)
    {
        RelationalTypeMapping? typeMapping = InferStringTypeMapping(instance, oldValue, newValue);
        SqlExpression typedInstance = this.ApplyStringTypeMapping(instance, typeMapping);

        return this._sqlExpressionFactory.Function(
            SqliteUnicodeFunctionNames.NoCaseReplaceFunction,
            [
                typedInstance,
                this.ApplyArgumentTypeMapping(oldValue, typeMapping),
                this.ApplyArgumentTypeMapping(newValue, typeMapping),
            ],
            nullable: true,
            argumentsPropagateNullability: [true, true, true],
            typeof(string),
            typedInstance.TypeMapping);
    }

    /// <summary>
    /// Translates <see cref="string.StartsWith(string)"/> or <see cref="string.StartsWith(char)"/>.
    /// </summary>
    /// <param name="instance">The string to check.</param>
    /// <param name="prefix">The prefix.</param>
    /// <returns>The translation.</returns>
    /// <remarks>
    /// <c>nocase_startswith(x, s)</c>. EF Core's own translation can't be kept: for a constant or parameter it uses LIKE, which ignores the collation
    /// and only ignores the case of ASCII letters; for a column argument it compares <c>substr(x, 1, length(s))</c> with <c>s</c>, which uses the collation
    /// of <c>s</c>, and can cut the prefix in the wrong place when the match is a different length (é against e + a combining accent).
    /// nocase_startswith uses the culture-aware IsPrefix, which handles both and needs no LIKE escaping.
    /// </remarks>
    private SqlExpression TranslateStartsWith(SqlExpression instance, SqlExpression prefix)
    {
        return this.BoolFunction(SqliteUnicodeFunctionNames.NoCaseStartsWithFunction, instance, prefix);
    }

    /// <summary>
    /// Translates <see cref="string.Trim(char)"/>, <see cref="string.TrimStart(char)"/> or <see cref="string.TrimEnd(char)"/>, or one of their
    /// overloads that take a <see cref="char"/> array.
    /// </summary>
    /// <param name="functionName">SQLite's function: trim, ltrim or rtrim. The nocase_* version of it is used.</param>
    /// <param name="instance">The string to trim.</param>
    /// <param name="arguments">The method's arguments: the characters to trim.</param>
    /// <returns>
    /// The translation, or <see langword="null"/> to use EF Core's own translation if the characters aren't a constant or a <see cref="char"/> variable.
    /// </returns>
    /// <remarks>
    /// <c>nocase_trim(x, 'chars')</c> with the characters as one string constant or a <see cref="char"/> parameter (or nocase_ltrim, nocase_rtrim):
    /// the same shape as EF Core's own translation with trim. As in SQLite, the result has no collation. The methods without characters trim
    /// white space, which has no case, so they're left to EF Core.
    /// </remarks>
    private SqlExpression? TranslateTrim(string functionName, SqlExpression instance, IReadOnlyList<SqlExpression> arguments)
    {
        // A char variable arrives as a parameter, which Microsoft.Data.Sqlite binds as text. EF Core can't send a char[] as a parameter,
        // so a char[] variable is left to EF Core, which trims it on the client.
        SqlExpression? characters = arguments[0] switch
        {
            SqlConstantExpression { Value: char value } => this._sqlExpressionFactory.Constant(new string(value, 1), instance.TypeMapping),
            SqlConstantExpression { Value: char[] { Length: > 0 } value } => this._sqlExpressionFactory.Constant(new string(value), instance.TypeMapping),
            SqlParameterExpression parameter when parameter.Type == typeof(char) => this._sqlExpressionFactory.ApplyDefaultTypeMapping(parameter),
            _ => null,
        };

        if (characters is null)
        {
            return null;
        }

        // The nocase_* function is the built-in's name with the nocase_ prefix (as SqliteUnicodeFunctionNames defines them).
        return this._sqlExpressionFactory.Function(
            SqliteUnicodeFunctionNames.NoCasePrefix + functionName,
            [instance, characters],
            nullable: true,
            argumentsPropagateNullability: [true, true],
            typeof(string),
            instance.TypeMapping);
    }

    /// <summary>
    /// Creates a call to nocase_instr.
    /// </summary>
    /// <param name="instance">The string to search.</param>
    /// <param name="search">The string or character to find.</param>
    /// <returns>The call.</returns>
    private SqlExpression NoCaseInstr(SqlExpression instance, SqlExpression search)
    {
        RelationalTypeMapping? typeMapping = InferStringTypeMapping(instance, search);

        return this._sqlExpressionFactory.Function(
            SqliteUnicodeFunctionNames.NoCaseInstrFunction,
            [this.ApplyStringTypeMapping(instance, typeMapping), this.ApplyArgumentTypeMapping(search, typeMapping)],
            nullable: true,
            argumentsPropagateNullability: [true, true],
            typeof(int));
    }

    /// <summary>
    /// Creates a call to a nocase_* function that takes two strings and returns a boolean.
    /// </summary>
    /// <param name="functionName">The function.</param>
    /// <param name="instance">The first argument, the string the method is called on.</param>
    /// <param name="argument">The second argument, a string or character.</param>
    /// <returns>The call.</returns>
    private SqlExpression BoolFunction(string functionName, SqlExpression instance, SqlExpression argument)
    {
        RelationalTypeMapping? typeMapping = InferStringTypeMapping(instance, argument);

        SqlExpression function = this._sqlExpressionFactory.Function(
            functionName,
            [this.ApplyStringTypeMapping(instance, typeMapping), this.ApplyArgumentTypeMapping(argument, typeMapping)],
            nullable: true,
            argumentsPropagateNullability: [true, true],
            typeof(bool));

        return this._sqlExpressionFactory.ApplyDefaultTypeMapping(function);
    }

    /// <summary>
    /// Applies a string type mapping to a method argument, or the default type mapping if the argument is a character.
    /// </summary>
    /// <param name="argument">The argument.</param>
    /// <param name="typeMapping">The string type mapping.</param>
    /// <returns>The argument with a type mapping.</returns>
    private SqlExpression ApplyArgumentTypeMapping(SqlExpression argument, RelationalTypeMapping? typeMapping)
    {
        return argument.Type == typeof(char)
            ? this._sqlExpressionFactory.ApplyDefaultTypeMapping(argument)
            : this.ApplyStringTypeMapping(argument, typeMapping);
    }

    /// <summary>
    /// Applies a string type mapping to a string, or the default string type mapping if there's none to apply.
    /// </summary>
    /// <param name="expression">The string.</param>
    /// <param name="typeMapping">The string type mapping, or <see langword="null"/> if none could be inferred (see <see cref="InferStringTypeMapping"/>).</param>
    /// <returns>The string with a type mapping.</returns>
    private SqlExpression ApplyStringTypeMapping(SqlExpression expression, RelationalTypeMapping? typeMapping)
    {
        // A constant or parameter has no type mapping of its own, and EF Core can't write one in SQL without one.
        return typeMapping is null
            ? this._sqlExpressionFactory.ApplyDefaultTypeMapping(expression)
            : this._sqlExpressionFactory.ApplyTypeMapping(expression, typeMapping);
    }

    /// <summary>
    /// Gets the collation of a column from the design-time model.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <returns>The collation, or <see langword="null"/> if it has none or it can't be found.</returns>
    private string? GetCollation(IColumnBase column)
    {
        // The collation is read from the property mapped to the column, of an entity type or a complex type, in the design-time model
        // (the runtime model doesn't keep collations). We don't use LINQ here to save on memory allocation.
        IModel designTimeModel = this._designTimeModel.Model;
        IReadOnlyList<IColumnMappingBase> mappings = column.PropertyMappings;

        for (int index = 0; index < mappings.Count; index++)
        {
            IProperty property = mappings[index].Property;
            string? collation = FindDesignTimeType(designTimeModel, property.DeclaringType)?.FindProperty(property.Name)?.GetCollation();

            if (collation is not null)
            {
                return collation;
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the collation a string method uses, following SQLite's rules for a comparison, with the string being searched as the left-hand
    /// operand and the string being searched for as the right-hand one.
    /// </summary>
    /// <param name="searched">The string being searched (the instance, or the match expression for <c>EF.Functions.Like</c>).</param>
    /// <param name="searchedFor">The string being searched for, or <see langword="null"/> if the method has none.</param>
    /// <returns>The collation, or <see langword="null"/> if it's BINARY or isn't known.</returns>
    private string? GetMethodCollation(SqlExpression searched, SqlExpression? searchedFor)
    {
        // An explicit collation (COLLATE) comes first, the left-hand one before the right-hand one (https://sqlite.org/datatype3.html#collation).
        if (searched is CollateExpression searchedCollate)
        {
            return searchedCollate.Collation;
        }

        if (searchedFor is CollateExpression searchedForCollate)
        {
            return searchedForCollate.Collation;
        }

        // Then the collation of a column, the left-hand one before the right-hand one. A column without a collation is BINARY, so it still
        // decides. So does a column whose collation can't be found (one EF Core reads from a subquery, or from raw SQL), which leaves
        // EF Core's own translation. Anything else (a constant, a parameter, a function, a concatenation, COALESCE, CASE or a subquery)
        // has no collation.
        if (searched is ColumnExpression searchedColumn)
        {
            return searchedColumn.Column is null ? null : this.GetCollation(searchedColumn.Column);
        }

        if (searchedFor is ColumnExpression searchedForColumn)
        {
            return searchedForColumn.Column is null ? null : this.GetCollation(searchedForColumn.Column);
        }

        return null;
    }

    #endregion private methods

    #region private MethodTranslation struct

    /// <summary>
    /// The translation of a method, and where to find the expressions whose collation decides it.
    /// </summary>
    /// <param name="ColumnIndex">
    /// The index of the argument that holds the string being searched (the match expression for <c>EF.Functions.Like</c>), or <see langword="null"/>
    /// if it's the instance the method is called on.
    /// </param>
    /// <param name="ArgumentIndex">
    /// The index of the argument that holds the string being searched for (the search string, the old value for <c>Replace</c>, the pattern for
    /// <c>EF.Functions.Like</c>), the right-hand operand when SQLite's rules decide the collation (see <see cref="GetMethodCollation"/>), or
    /// <see langword="null"/> if the method has none.
    /// </param>
    /// <param name="Translate">
    /// The translation, which takes the translator, the string being searched and the method's arguments (already found to use the NOCASE
    /// collation, see <see cref="GetMethodCollation"/>), and returns the SQL, or <see langword="null"/> to use EF Core's own translation.
    /// </param>
    private readonly record struct MethodTranslation(int? ColumnIndex, int? ArgumentIndex, Func<SqliteNoCaseTranslator, SqlExpression, IReadOnlyList<SqlExpression>, SqlExpression?> Translate);

    #endregion private MethodTranslation struct
}
