### TODO - Solution review (29 November 2026)

These came from a third review of the whole solution, on `Development` at e8b466a, after every item from the 27 November review had been fixed. Every file in the library, the test project, the docs and the build and package files was read.

Each item gives its severity and how it was checked:
* **reproduced**: run against SQLite or SQL Server (a SQL Server was available for this review);
* **read**: found by reading the code.

Checked and found fine, so these don't need looking at again:
* **ExecuteUpdate state and interceptor:** `ExecuteUpdateState` is checked, set and reset in the documented order, the pooled context reset works, and the interceptor only captures ExecuteUpdate / ExecuteDelete commands.
* **SQL cache:** the ExecuteXxx variant and the table hints are both tags in the expression, and a new generator is made for each command.
* **Custom query generators:** the DELETE / UPDATE / INSERT SQL on both databases, the RETURNING / OUTPUT checks, the discriminator setter, the table hints keys and the SQLite stemming table swap.
* **Tokenizer and paging:** quotes and escapes (`''`, `N''`, `[ ]` with `]]`, `""`, SQLite backticks), nested and unclosed comments, brackets, `;WITH`, CTEs, `ORDER BY` in brackets or window functions, `OPTION` / `FOR XML`, the paging maths, parameter reuse between the count and page queries, and nulls (except the SQL Server derived tables in item 37).
* **Other utilities:** `CreateGuid`, `GetDelimitedIdentifier`, `DoesDatabaseExistAsync`, `GetDbContext`, `IsUniqueConstraintException`, the translator plugin registration, the `Match` translator and the SQLite stemming alias lookup.
* **NOCASE replacement:** the `KeepCollation` interceptor didn't break or change any query tried; NULLs, trailing spaces, sort order, `lower` / `upper` with surrogate pairs, `nocase_instr` positions, LIKE escapes and backtracking, `Replace` with an empty search, the ß / æ / œ expansion, and the once per connection registration.
* **Docs and package:** every class, method and test named in CLAUDE.md exists; the DefaultDocumentation output is up to date; the package has the right id, version, licence, ReadMe, XML docs, dependencies, repository URL, release notes and embedded PDB.
* **Tests:** every test has a three part name, a matching DisplayName and the documented region layout (except item 45), gets its `TestContext` through the constructor, passes its cancellation token everywhere and has at least one assert, and none use `async void`, `CancellationToken.None`, `Path.GetTempPath` or static mutable state.

#### Bugs

37. **ExecutePagedQueryAsync fails on SQL Server for a query with an unnamed or repeated column** (medium, reproduced).
    * **Why:** the count query wraps the caller's query as a derived table (`SELECT COUNT(*) FROM (query) AS t`), and so does the page query when there's no `ORDER BY` (`SELECT * FROM (query) AS t ORDER BY (SELECT NULL)`). SQL Server needs every column of a derived table to have a name, and the names to be different. `SELECT Name, COUNT(*) FROM T GROUP BY Name` fails with Msg 8155 ("No column name was specified for column 2 of 't'"), and a join that selects two `Id` columns (`SELECT o.Id, c.Id ...`, or `SELECT *` over a join) fails with Msg 8156 ("The column 'Id' was specified multiple times for 't'"). Both were run against SQL Server; the page query on its own (with an `ORDER BY`) runs. SQLite allows both. No test has an unnamed or repeated column.
    * **Checked against SQL Server** (read-only queries on `tempdb` system views):
      * Paging a `GROUP BY` with an unnamed `COUNT(*)`, or a join with two `object_id` columns, with `ORDER BY (SELECT NULL)` added directly: works.
      * Paging a `DISTINCT` query with `ORDER BY (SELECT NULL)`: Msg 145 ("ORDER BY items must appear in the select list if SELECT DISTINCT is specified"), which is why it's wrapped today.
      * Paging a `DISTINCT` query with an unnamed column, or a `UNION` with unnamed columns, with `ORDER BY 1`: works.
      * Counting with the select list replaced, `SELECT COUNT(*) FROM (SELECT 1 AS c FROM ... GROUP BY type) AS t`: works, and counts the groups.
      * Counting a wrapped `DISTINCT` query with an unnamed column: Msg 8155, with no way round it.
    * **Fix, page query (SQL Server, no `ORDER BY`):** never wrap. Add `ORDER BY (SELECT NULL)` to a plain query directly (as before 7.0.0.0), and `ORDER BY 1` to a `DISTINCT` or set operation (`UNION`, `INTERSECT`, `EXCEPT`) query, which SQL Server accepts on those. `ORDER BY 1` sorts by the first column, but `DISTINCT` and `UNION` already sort or hash, and without an `ORDER BY` the order isn't defined anyway. Paging then never needs the column names.
    * **Fix, count query (SQL Server):**
      * A plain query (no top level `DISTINCT` or set operation, and not starting with a bracket) is still wrapped, with its select list replaced by `1 AS c`, so its column names don't matter. A `GROUP BY` still gives one row per group. This is safe on SQL Server, as `WHERE`, `GROUP BY` and `HAVING` can't refer to select list aliases, and the count already drops the `ORDER BY`.
      * A `DISTINCT` or set operation query must still be wrapped with its own columns, so on SQL Server its columns must have names and the names must differ. Document this. The alternatives aren't worth it: `AS t(c1, c2, ...)` needs the number of columns, which `*` hides, and asking SQL Server with `sp_describe_first_result_set` costs an extra round trip on every call.
    * **SQLite stays as it is:** it allows unnamed and repeated columns in a subquery, and lets `WHERE`, `GROUP BY` and `HAVING` use select list aliases (`GROUP BY f` for `TestField AS f`), so replacing its select list could break a valid query.
    * **Code:**
      * `SqlDialect.Analyse` records in `SqlQueryShape`, from the existing tokens and as positions in the original string (so `{0}` placeholders survive): whether the main query starts `SELECT DISTINCT`, whether it has a set operator at the top level (or starts with a bracket), and where its select list is (from after `SELECT [ALL]` to the first top level `FROM`, or to the end of the query if there isn't one).
      * `SqlServerDialect.BuildCountSql` and `BuildPagedSql` use them to choose the forms above.
      * Add the `DISTINCT` / set operation limitation to the `ExecutePagedQueryAsync` remarks, and update the paging entries in the 7.0.0.0 ChangeLog (the ones on paging wrong counts and on SQL Server's `ORDER BY` error).
    * **Tests:**
      * `SqlDialectTests` cases for the new SQL.
      * SQL Server rows in `ExecutePagedQueryTests` for a `GROUP BY` with `COUNT(*)`, and a join with two columns of the same name, each with and without an `ORDER BY`.
      * For the join, check that EF Core's `SqlQueryRaw` can read a result with two columns of the same name into the result type. If it can't, that's a limit of `SqlQueryRaw`, not of the paging, and the test uses a type that only reads one of them.

#### Documentation


#### Tests

43. **Tests that never open a database still use their own dummy connection strings** (low, read).
    * **Why:** CLAUDE.md says a context that only builds the model or generates SQL uses `DatabaseUtils.GetDummyConnectionString`. These use their own: `TableHintsTests` (16 contexts with `"Server=localhost;Initial Catalog=Dummy"`), `ExecuteInsertAsync_SqlServerUnclosedBlockComment_ThrowsArgumentException` in `ExecuteInsertRawSqlTests`, `ExecuteInsertTests` (line 317), `FreeTextSearchFunctionTests` (line 406), and `GetDatabaseType_DatabaseFacade_ReturnsDatabaseType` / `GetDatabaseType_MigrationBuilder_ReturnsDatabaseType` in `DatabaseTypeTests` (`"Dummy"`). The three tests in `CustomQueryGeneratorExtensionsTests`, and `FreeTextSearch_WithOtherTranslations_TranslatesAll` / `FreeTextSearch_NonConstantArgument_ThrowsInvalidOperationException`, pass a connection string in their data rows as well as the database type, so they don't need the parameter at all.
    * **Fix:** use `GetDummyConnectionString(databaseType)`, and drop the connection string parameter from those data rows.

44. **Argument checks that don't need a database open a real SQLite one** (low, read).
    * **Why:** the null, empty and out of range argument tests in `ExecutePagedQueryTests` (`NullFormattableSql`, `NullOrEmptyStringSql`, the two `NegativePage` and two `InvalidPageSize` tests, `NullParameters`), and the same tests in `ExecuteScalarTests`, `ExecuteQueryTests`, `ExecuteNonQueryTests` and `ExecuteInsertRawSqlTests` (including `InvalidStringSql`), call `OpenDatabaseAsync(DatabaseTypes.Sqlite)`, although the exception is thrown before the database is used. So they're inconclusive when the SQLite tests are turned off, and each one creates a database file.
    * **Fix:** use a context with `GetDummyConnectionString(DatabaseTypes.Sqlite)`.

45. **Two test regions don't match the names of their tests** (low, read).
    * **Why:** in `SqlDialectTests`, `BuildPagedSql_SqlServerTop_ThrowsNotSupportedException` is in `#region BuildCountSql and BuildPagedSql tests`, whose other tests start `BuildCountSqlAndBuildPagedSql_`. In `SqliteNoCaseFunctionsTests`, the tests in `#region nocase_ltrim, nocase_rtrim and nocase_trim tests` start `NoCaseTrim_`, where the other combined regions name each function (`NoCaseEndsWithAndStartsWith_`, `LowerAndUpper_`).
    * **Fix:** move `BuildPagedSql_SqlServerTop_ThrowsNotSupportedException` to a `#region BuildPagedSql tests`, and rename the trim tests `NoCaseLTrimRTrimAndTrim_...` (or split the region).

#### Package


#### Back burner

