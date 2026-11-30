// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;

namespace DotDoc.EntityFrameworkCore.Extensions.SqlParser;

/// <summary>
/// The SQL rules for a database type, used to split a SELECT statement into its parts and build count and paged versions of it.
/// </summary>
/// <remarks>
/// <para>
/// This is not a full SQL parser. It splits the SQL into tokens (skipping whitespace, comments, strings and quoted identifiers)
/// and tracks the bracket depth, which is enough to find the top level clauses reliably.
/// </para>
/// <para>
/// To support a new database, derive a class from this one, override the members that differ (quotes, comments, trailing
/// clauses, any clause allowed before the common table expressions and how a query is paged) and add it to <see cref="For(string?)"/>.
/// </para>
/// </remarks>
internal abstract class SqlDialect
{
    #region public properties

    /// <summary>
    /// Gets the alias given to the original query when it is wrapped to count the rows.
    /// </summary>
    public virtual string CountAlias => "t";

    #endregion public properties

    #region protected properties

    /// <summary>
    /// Gets the quoted tokens (strings and quoted identifiers) supported by the database.
    /// </summary>
    protected abstract IReadOnlyList<SqlQuote> Quotes { get; }

    /// <summary>
    /// Gets a value indicating whether block comments can be nested, e.g. /* a /* b */ c */.
    /// </summary>
    protected abstract bool NestedBlockComments { get; }

    /// <summary>
    /// Gets a value indicating whether a block comment can be left unclosed, in which case it runs to the end of the SQL.
    /// </summary>
    protected abstract bool UnclosedBlockComments { get; }

    #endregion protected properties

    #region public methods

    /// <summary>
    /// Get the <see cref="SqlDialect"/> for a database type.
    /// </summary>
    /// <param name="databaseType">The database type (one of the <see cref="DatabaseTypes"/> values).</param>
    /// <returns>The <see cref="SqlDialect"/>.</returns>
    /// <exception cref="UnsupportedDatabaseTypeException">The database type is not supported.</exception>
    public static SqlDialect For(string? databaseType)
    {
        return databaseType switch
        {
            DatabaseTypes.Sqlite => SqliteDialect.Instance,
            DatabaseTypes.SqlServer => SqlServerDialect.Instance,
            _ => throw new UnsupportedDatabaseTypeException(nameof(databaseType))
        };
    }

    /// <summary>
    /// Split SQL into tokens. Whitespace and comments are skipped.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <returns>The tokens, in the order they appear in the SQL.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="sql"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The SQL has an unclosed quote, comment or bracket, or an unexpected closing bracket.</exception>
    public IReadOnlyList<SqlToken> Tokenize(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);

        List<SqlToken> tokens = [];
        int depth = 0;
        int i = 0;

        while (i < sql.Length)
        {
            char c = sql[i];

            if (char.IsWhiteSpace(c))
            {
                i++;
            }
            else if (c == '-' && CharAt(sql, i + 1) == '-')
            {
                i = SkipLineComment(sql, i);
            }
            else if (c == '/' && CharAt(sql, i + 1) == '*')
            {
                i = this.SkipBlockComment(sql, i);
            }
            else if (c == '(')
            {
                tokens.Add(new(SqlTokenType.OpenBracket, "(", i, depth));
                depth++;
                i++;
            }
            else if (c == ')')
            {
                depth--;

                if (depth < 0)
                {
                    throw new ArgumentException($"The SQL has an unexpected ')' at position {i}.", nameof(sql));
                }

                tokens.Add(new(SqlTokenType.CloseBracket, ")", i, depth));
                i++;
            }
            else
            {
                // Let the dialect read any tokens only it supports (e.g. PostgreSQL dollar quoted strings) first.
                if (!this.TryReadDialectToken(sql, i, out int end, out SqlTokenType type))
                {
                    (end, type) = this.ReadToken(sql, i);
                }

                tokens.Add(new(type, sql[i..end], i, depth));
                i = end;
            }
        }

        if (depth != 0)
        {
            throw new ArgumentException("The SQL has an unclosed '('.", nameof(sql));
        }

        return tokens;
    }

    /// <summary>
    /// Split a SELECT statement into its parts.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <returns>A <see cref="SqlQueryShape"/> describing the parts of the statement.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="sql"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The SQL is empty, is more than one statement, or has unclosed quotes, comments or brackets.</exception>
    /// <exception cref="NotSupportedException">The SQL is not a SELECT statement, is already paged, or has a clause that can't be paged.</exception>
    public SqlQueryShape Analyse(string sql)
    {
        IReadOnlyList<SqlToken> tokens = this.Tokenize(sql);

        // Ignore leading and trailing semicolons (comments are already skipped). A leading one is common in T-SQL (;WITH), as a WITH must
        // follow a statement that ends with a semicolon. Anything after another semicolon is a second statement. The leading semicolons
        // stay in the prefix, which both databases accept as empty statements.
        int first = 0;
        while (first < tokens.Count && tokens[first].Type == SqlTokenType.Semicolon)
        {
            first++;
        }

        int last = tokens.Count - 1;
        while (last >= first && tokens[last].Type == SqlTokenType.Semicolon)
        {
            last--;
        }

        if (last < first)
        {
            throw new ArgumentException("The SQL does not contain a query.", nameof(sql));
        }

        for (int i = first; i < last; i++)
        {
            if (tokens[i].Type == SqlTokenType.Semicolon)
            {
                throw new ArgumentException("The SQL must contain a single statement.", nameof(sql));
            }
        }

        int queryIndex = this.FindQueryStart(tokens, first, last);

        // The outer ORDER BY is the last ORDER BY at the top level - ORDER BYs in subqueries, window functions etc. are inside brackets.
        int orderByIndex = -1;
        for (int i = last - 1; i > queryIndex; i--)
        {
            if (tokens[i].Depth == 0 && tokens[i].IsWord("ORDER") && tokens[i + 1].IsWord("BY"))
            {
                orderByIndex = i;
                break;
            }
        }

        // Trailing clauses (e.g. LIMIT or OPTION) can only come after the ORDER BY, if there is one.
        int tailIndex = -1;
        for (int i = orderByIndex >= 0 ? orderByIndex + 2 : queryIndex + 1; i <= last; i++)
        {
            if (tokens[i].Depth != 0)
            {
                continue;
            }

            SqlTrailingClause clause = this.GetTrailingClause(tokens, i, orderByIndex >= 0);

            if (clause == SqlTrailingClause.Paging)
            {
                throw new NotSupportedException($"The query is already paged ('{tokens[i].Text}' clause), so it can't be paged again.");
            }

            if (clause == SqlTrailingClause.Unsupported)
            {
                throw new NotSupportedException($"A query with a '{tokens[i].Text} {TokenTextAt(tokens, i + 1)}' clause can't be paged.");
            }

            if (clause == SqlTrailingClause.Hint)
            {
                tailIndex = i;
                break;
            }
        }

        // Work out where each part ends, using the end of the last token in it, so whitespace and comments between parts are left out.
        int afterOrderByIndex = tailIndex >= 0 ? tailIndex : last + 1;
        int afterQueryIndex = orderByIndex >= 0 ? orderByIndex : afterOrderByIndex;

        return new SqlQueryShape(
            sql,
            tokens,
            queryIndex,
            queryEnd: tokens[afterQueryIndex - 1].End,
            orderByStart: orderByIndex >= 0 ? tokens[orderByIndex].Start : null,
            orderByEnd: orderByIndex >= 0 ? tokens[afterOrderByIndex - 1].End : null,
            tailStart: tailIndex >= 0 ? tokens[tailIndex].Start : null,
            contentEnd: tokens[last].End,
            isDistinctOrSetOperation: IsDistinctOrSetOperation(tokens, queryIndex, afterQueryIndex),
            columnCount: CountColumns(tokens, queryIndex, afterQueryIndex));
    }

    /// <summary>
    /// Build a query that counts the rows returned by the original query.
    /// </summary>
    /// <param name="shape">The parts of the original query.</param>
    /// <returns>The count query.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="shape"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The query is wrapped rather than having its column list replaced, so DISTINCT, GROUP BY and UNION queries are counted correctly.
    /// The database merges the wrapped query into the count, so the rows are not returned. The outer ORDER BY is removed because
    /// it isn't needed for a count (and some databases would sort every row before counting them). The trailing clause is left
    /// out - override this method if the database needs it (e.g. SQL Server OPTION).
    /// </remarks>
    public virtual string BuildCountSql(SqlQueryShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);

        // The line breaks stop a trailing -- comment from hiding the closing bracket.
        return $"{shape.Prefix}SELECT COUNT(*) FROM ({Environment.NewLine}{shape.Query}{Environment.NewLine}) AS {this.CountAlias}";
    }

    /// <summary>
    /// Build a query that returns one page of the rows returned by the original query.
    /// </summary>
    /// <param name="shape">The parts of the original query.</param>
    /// <param name="limitParamPos">Position of the limit (page size) value in the parameters collection.</param>
    /// <param name="offsetParamPos">Position of the offset value in the parameters collection.</param>
    /// <returns>The paged query, with {limitParamPos} and {offsetParamPos} placeholders for the page size and offset.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="shape"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">The query can't be paged by this database (e.g. SQL Server TOP queries).</exception>
    public abstract string BuildPagedSql(SqlQueryShape shape, int limitParamPos, int offsetParamPos);

    #endregion public methods

    #region protected methods

    /// <summary>
    /// Check if a top level token starts a trailing clause (e.g. LIMIT or OPTION).
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="index">The index of the token to check.</param>
    /// <param name="afterOrderBy">A value indicating whether the token is after the outer ORDER BY.</param>
    /// <returns>The type of clause the token starts.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="tokens"/> is <see langword="null"/>.</exception>
    /// <remarks>Use the next token to avoid treating an unquoted column name (e.g. Option) as a keyword.</remarks>
    protected abstract SqlTrailingClause GetTrailingClause(IReadOnlyList<SqlToken> tokens, int index, bool afterOrderBy);

    /// <summary>
    /// Read a token that only this database supports (e.g. PostgreSQL dollar quoted strings).
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="start">The position of the token.</param>
    /// <param name="end">The position immediately after the token (out).</param>
    /// <param name="type">The token type (out).</param>
    /// <returns><see langword="true"/> if a token was read, otherwise <see langword="false"/>.</returns>
    protected virtual bool TryReadDialectToken(string sql, int start, out int end, out SqlTokenType type)
    {
        end = start;
        type = SqlTokenType.Symbol;
        return false;
    }

    /// <summary>
    /// Check if the token after a WITH starts a clause, a word followed by brackets, that this database allows before the common table
    /// expressions (e.g. SQL Server's XMLNAMESPACES (...)).
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="index">The index of the token after the WITH.</param>
    /// <param name="last">The index of the last token in the statement.</param>
    /// <returns><see langword="true"/> if it starts such a clause, otherwise <see langword="false"/>.</returns>
    protected virtual bool IsWithPrefixClause(IReadOnlyList<SqlToken> tokens, int index, int last)
    {
        return false;
    }

    /// <summary>
    /// Check if a character can start an unquoted word (keyword, identifier or variable).
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns><see langword="true"/> if it can, otherwise <see langword="false"/>.</returns>
    protected virtual bool IsWordStart(char c)
    {
        return char.IsLetter(c) || c == '_' || c == '@' || c == '#';
    }

    /// <summary>
    /// Check if a character can be part of an unquoted word (keyword, identifier or variable).
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns><see langword="true"/> if it can, otherwise <see langword="false"/>.</returns>
    protected virtual bool IsWordPart(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_' || c == '@' || c == '#' || c == '$';
    }

    #endregion protected methods

    #region private methods

    /// <summary>
    /// Get the character at a position, or '\0' if the position is past the end of the SQL.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="index">The position.</param>
    /// <returns>The character.</returns>
    private static char CharAt(string sql, int index)
    {
        return index < sql.Length ? sql[index] : '\0';
    }

    /// <summary>
    /// Get the text of a token, or an empty string if the index is past the last token.
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="index">The token index.</param>
    /// <returns>The token text.</returns>
    private static string TokenTextAt(IReadOnlyList<SqlToken> tokens, int index)
    {
        return index < tokens.Count ? tokens[index].Text : string.Empty;
    }

    /// <summary>
    /// Find the bracket that closes an open bracket. <see cref="Tokenize(string)"/> has already checked the brackets match.
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="openIndex">The index of the open bracket.</param>
    /// <returns>The index of the close bracket.</returns>
    private static int FindCloseBracket(IReadOnlyList<SqlToken> tokens, int openIndex)
    {
        // Brackets have the depth of the text outside them, so the close bracket is the next one at the same depth.
        int depth = tokens[openIndex].Depth;
        int i = openIndex + 1;

        while (tokens[i].Type != SqlTokenType.CloseBracket || tokens[i].Depth != depth)
        {
            i++;
        }

        return i;
    }

    /// <summary>
    /// Check whether the token at an index in the statement is a word.
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="index">The index of the token.</param>
    /// <param name="last">The index of the last token in the statement.</param>
    /// <param name="word">The word.</param>
    /// <returns><see langword="true"/> if the index is in the statement and the token is the word (in any case), otherwise <see langword="false"/>.</returns>
    private static bool IsWordAt(IReadOnlyList<SqlToken> tokens, int index, int last, string word)
    {
        return index >= 0 && index <= last && tokens[index].IsWord(word);
    }

    /// <summary>
    /// Read a quoted token, allowing for escaped quotes.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="start">The position of the opening quote.</param>
    /// <param name="quote">The quote rules.</param>
    /// <returns>The position immediately after the closing quote.</returns>
    /// <exception cref="ArgumentException">The quote is not closed.</exception>
    private static int ReadQuoted(string sql, int start, SqlQuote quote)
    {
        int i = start + 1;

        while (i < sql.Length)
        {
            if (sql[i] == quote.Close)
            {
                if (quote.DoubledCloseIsEscape && CharAt(sql, i + 1) == quote.Close)
                {
                    i += 2;
                    continue;
                }

                return i + 1;
            }

            i++;
        }

        throw new ArgumentException($"The SQL has an unclosed {quote.Open} at position {start}.", nameof(sql));
    }

    /// <summary>
    /// Read characters while they match a condition.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="start">The position to start reading from.</param>
    /// <param name="condition">The condition.</param>
    /// <returns>The position of the first character that doesn't match.</returns>
    private static int ReadWhile(string sql, int start, Func<char, bool> condition)
    {
        int i = start;

        while (i < sql.Length && condition(sql[i]))
        {
            i++;
        }

        return i;
    }

    /// <summary>
    /// Skip a -- line comment.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="start">The position of the comment.</param>
    /// <returns>The position immediately after the comment.</returns>
    private static int SkipLineComment(string sql, int start)
    {
        int end = sql.IndexOf('\n', start);
        return end < 0 ? sql.Length : end + 1;
    }

    /// <summary>
    /// Check if the main query is a SELECT DISTINCT, or a set operation (a top level UNION, INTERSECT or EXCEPT, or a query that starts with a bracket).
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="queryIndex">The index of the first token of the main query.</param>
    /// <param name="queryEndIndex">The index of the first token after the main query (its ORDER BY or trailing clause, or past the last token).</param>
    /// <returns><see langword="true"/> if it is, otherwise <see langword="false"/>.</returns>
    private static bool IsDistinctOrSetOperation(IReadOnlyList<SqlToken> tokens, int queryIndex, int queryEndIndex)
    {
        // A query that starts with a bracket is part of a set operation, e.g. (SELECT ...) UNION (SELECT ...), or a set operation on its own.
        if (tokens[queryIndex].Type == SqlTokenType.OpenBracket
            || (queryIndex + 1 < queryEndIndex && tokens[queryIndex + 1].IsWord("DISTINCT")))
        {
            return true;
        }

        for (int i = queryIndex + 1; i < queryEndIndex; i++)
        {
            if (tokens[i].Depth == 0 && (tokens[i].IsWord("UNION") || tokens[i].IsWord("INTERSECT") || tokens[i].IsWord("EXCEPT")))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Count the columns in the main query's select list (the first one, for a set operation).
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="queryIndex">The index of the first token of the main query.</param>
    /// <param name="queryEndIndex">The index of the first token after the main query (its ORDER BY or trailing clause, or past the last token).</param>
    /// <returns>
    /// The number of columns, or <see langword="null"/> if they can't be counted: a column is <c>*</c> or <c>table.*</c> (as many columns
    /// as the table has), or the query uses TOP (whose value would be read as a column).
    /// </returns>
    private static int? CountColumns(IReadOnlyList<SqlToken> tokens, int queryIndex, int queryEndIndex)
    {
        // A set operation takes its column names from its first query, so for a query that starts with brackets, e.g.
        // (SELECT ...) UNION (SELECT ...), count the first SELECT inside them, whose select list can end at its close bracket.
        int selectIndex = queryIndex;
        int selectEndIndex = queryEndIndex;

        while (tokens[selectIndex].Type == SqlTokenType.OpenBracket)
        {
            selectEndIndex = FindCloseBracket(tokens, selectIndex);
            selectIndex++;
        }

        if (!tokens[selectIndex].IsWord("SELECT"))
        {
            return null;
        }

        int i = selectIndex + 1;

        if (i < selectEndIndex && (tokens[i].IsWord("ALL") || tokens[i].IsWord("DISTINCT")))
        {
            i++;
        }

        if (i >= selectEndIndex || tokens[i].IsWord("TOP"))
        {
            return null;
        }

        // The select list ends at the first keyword at the SELECT's own depth that can follow it (or the end of the query, e.g. SELECT 1, 2),
        // and each comma at that depth starts another column. Commas in brackets (function arguments, subqueries) are inside a column.
        int depth = tokens[selectIndex].Depth;
        int count = 0;
        int columnStart = i;

        while (true)
        {
            bool atEnd = i == selectEndIndex || (tokens[i].Depth == depth && IsSelectListEnd(tokens, i, selectEndIndex));

            if (atEnd || (tokens[i].Depth == depth && tokens[i].Type == SqlTokenType.Symbol && tokens[i].Text == ","))
            {
                if (i == columnStart || IsAllColumns(tokens, columnStart, i - 1))
                {
                    return null;
                }

                count++;

                if (atEnd)
                {
                    return count;
                }

                columnStart = i + 1;
            }

            i++;
        }
    }

    /// <summary>
    /// Check if a token at the SELECT's own depth starts the clause that ends a select list.
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="index">The index of the token.</param>
    /// <param name="queryEndIndex">The index of the first token after the query (for a query in brackets, its close bracket).</param>
    /// <returns><see langword="true"/> if it does, otherwise <see langword="false"/>.</returns>
    private static bool IsSelectListEnd(IReadOnlyList<SqlToken> tokens, int index, int queryEndIndex)
    {
        SqlToken token = tokens[index];

        // GROUP and WINDOW can also be at the same depth as the SELECT, in a column: WITHIN GROUP (ORDER BY ...) after STRING_AGG, PERCENTILE_CONT etc.,
        // and a column or alias called Window (not a reserved word in SQL Server). So they only end the list as GROUP BY and as the
        // WINDOW clause (WINDOW name AS (...)).
        if (token.IsWord("GROUP"))
        {
            return index + 1 < queryEndIndex && tokens[index + 1].IsWord("BY");
        }

        if (token.IsWord("WINDOW"))
        {
            return index + 3 < queryEndIndex
                && tokens[index + 1].Type is SqlTokenType.Word or SqlTokenType.QuotedIdentifier
                && tokens[index + 2].IsWord("AS")
                && tokens[index + 3].Type == SqlTokenType.OpenBracket;
        }

        return token.IsWord("FROM") || token.IsWord("INTO") || token.IsWord("WHERE") || token.IsWord("HAVING")
            || token.IsWord("UNION") || token.IsWord("INTERSECT") || token.IsWord("EXCEPT");
    }

    /// <summary>
    /// Check if a column in a select list is <c>*</c> or <c>table.*</c>.
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="first">The index of the column's first token.</param>
    /// <param name="last">The index of the column's last token.</param>
    /// <returns><see langword="true"/> if it is, otherwise <see langword="false"/>.</returns>
    private static bool IsAllColumns(IReadOnlyList<SqlToken> tokens, int first, int last)
    {
        // A * that ends a column after anything but a dot is a multiplication's operand (a * b ends with b, so it can't end with *).
        return tokens[last].Type == SqlTokenType.Symbol
            && tokens[last].Text == "*"
            && (first == last || (tokens[last - 1].Type == SqlTokenType.Symbol && tokens[last - 1].Text == "."));
    }

    /// <summary>
    /// Find the first token of the main query, skipping any WITH clause (common table expressions, and on SQL Server XMLNAMESPACES).
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="first">The index of the first token in the statement.</param>
    /// <param name="last">The index of the last token in the statement.</param>
    /// <returns>The index of the first token of the main query.</returns>
    /// <exception cref="NotSupportedException">The statement is not a SELECT query.</exception>
    private int FindQueryStart(IReadOnlyList<SqlToken> tokens, int first, int last)
    {
        if (tokens[first].IsWord("SELECT") || tokens[first].Type == SqlTokenType.OpenBracket)
        {
            return first;
        }

        if (tokens[first].IsWord("WITH"))
        {
            int queryIndex = this.SkipCommonTableExpressions(tokens, first, last);

            if (IsWordAt(tokens, queryIndex, last, "SELECT"))
            {
                return queryIndex;
            }
        }

        throw new NotSupportedException("Only SELECT queries can be paged.");
    }

    /// <summary>
    /// Skip the common table expressions after a WITH: <c>WITH [RECURSIVE] name [(columns)] AS [[NOT] MATERIALIZED] (query) [, ...]</c>,
    /// and any clause the database allows before them (<see cref="IsWithPrefixClause"/>, e.g. SQL Server's
    /// <c>WITH XMLNAMESPACES (...) [, name [(columns)] AS (query) ...]</c>).
    /// The syntax is checked, rather than taking the first top level SELECT as the main query, so that any other statement after the
    /// common table expressions (e.g. WITH ... INSERT INTO T SELECT ...) is rejected rather than paged, which would run it twice.
    /// </summary>
    /// <param name="tokens">The tokens.</param>
    /// <param name="withIndex">The index of the WITH.</param>
    /// <param name="last">The index of the last token in the statement.</param>
    /// <returns>The index of the token after the last common table expression, or -1 if the WITH clause doesn't follow the syntax.</returns>
    private int SkipCommonTableExpressions(IReadOnlyList<SqlToken> tokens, int withIndex, int last)
    {
        int i = withIndex + 1;

        if (this.IsWithPrefixClause(tokens, i, last))
        {
            // Skip the clause and its brackets. A comma means common table expressions follow, otherwise the main query does.
            i = FindCloseBracket(tokens, i + 1) + 1;

            if (i > last || tokens[i].Type != SqlTokenType.Symbol || tokens[i].Text != ",")
            {
                return i;
            }

            i++;
        }
        else if (IsWordAt(tokens, i, last, "RECURSIVE"))
        {
            i++;
        }

        while (true)
        {
            // The name, then an optional column list.
            if (i > last || tokens[i].Type is not (SqlTokenType.Word or SqlTokenType.QuotedIdentifier))
            {
                return -1;
            }

            i++;

            if (i <= last && tokens[i].Type == SqlTokenType.OpenBracket)
            {
                i = FindCloseBracket(tokens, i) + 1;
            }

            // AS, an optional [NOT] MATERIALIZED, then the query in brackets.
            if (!IsWordAt(tokens, i, last, "AS"))
            {
                return -1;
            }

            i++;

            if (IsWordAt(tokens, i, last, "NOT") && IsWordAt(tokens, i + 1, last, "MATERIALIZED"))
            {
                i += 2;
            }
            else if (IsWordAt(tokens, i, last, "MATERIALIZED"))
            {
                i++;
            }

            if (i > last || tokens[i].Type != SqlTokenType.OpenBracket)
            {
                return -1;
            }

            i = FindCloseBracket(tokens, i) + 1;

            // A comma means another common table expression follows.
            if (i > last || tokens[i].Type != SqlTokenType.Symbol || tokens[i].Text != ",")
            {
                return i;
            }

            i++;
        }
    }

    /// <summary>
    /// Read a quoted token, semicolon, word, number or symbol.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="start">The position of the token.</param>
    /// <returns>The position immediately after the token, and the token type.</returns>
    /// <exception cref="ArgumentException">The token is a quote that is not closed.</exception>
    private (int End, SqlTokenType Type) ReadToken(string sql, int start)
    {
        char c = sql[start];

        if (this.Quotes.FirstOrDefault(q => q.Open == c) is SqlQuote quote)
        {
            return (ReadQuoted(sql, start, quote), quote.Type);
        }

        if (c == ';')
        {
            return (start + 1, SqlTokenType.Semicolon);
        }

        if (this.IsWordStart(c))
        {
            return (ReadWhile(sql, start + 1, this.IsWordPart), SqlTokenType.Word);
        }

        if (char.IsAsciiDigit(c))
        {
            return (ReadWhile(sql, start + 1, ch => char.IsAsciiLetterOrDigit(ch) || ch == '.'), SqlTokenType.Number);
        }

        return (start + 1, SqlTokenType.Symbol);
    }

    /// <summary>
    /// Skip a /* block */ comment.
    /// </summary>
    /// <param name="sql">The SQL.</param>
    /// <param name="start">The position of the comment.</param>
    /// <returns>The position immediately after the comment (the end of the SQL if the comment is unclosed and the database allows it).</returns>
    /// <exception cref="ArgumentException">The comment is not closed, and the database doesn't allow an unclosed comment.</exception>
    private int SkipBlockComment(string sql, int start)
    {
        int nesting = 0;
        int i = start;

        while (i < sql.Length - 1)
        {
            if (sql[i] == '/' && sql[i + 1] == '*')
            {
                if (nesting == 0 || this.NestedBlockComments)
                {
                    nesting++;
                }

                i += 2;
            }
            else if (sql[i] == '*' && sql[i + 1] == '/')
            {
                nesting--;
                i += 2;

                if (nesting == 0)
                {
                    return i;
                }
            }
            else
            {
                i++;
            }
        }

        // Nothing after an unclosed comment is a token, so any SQL appended to the parts of the query can't end up inside it.
        return this.UnclosedBlockComments
            ? sql.Length
            : throw new ArgumentException($"The SQL has an unclosed /* comment at position {start}.", nameof(sql));
    }

    #endregion private methods
}
