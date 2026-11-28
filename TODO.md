### TODO - Solution review (27 November 2026)

These came from a second review of the whole solution, on `Development` at 99c6170, after every item from the 24 November review had been fixed. The library, the test project, the docs and the build and package files were reviewed area by area.

Each item gives its severity and how it was checked:
* **reproduced**: run against the built library on SQLite, in a scratch app outside the repo (or by running the tests);
* **read**: found by reading the code;
* **not run**: SQL Server only. There was no SQL Server to run it against, so it comes from reading the code and SQL Server's documented rules.

Checked and found fine, so these don't need looking at again:
* **ExecuteUpdate state and interceptor:** `ExecuteUpdateState` is checked, set and reset in the documented order, the pooled context reset works, and the interceptor only captures ExecuteUpdate / ExecuteDelete commands.
* **SQL cache:** the ExecuteXxx variant and the table hints are both tags in the expression, and a new generator is made for each command.
* **Tokenizer and paging:** quotes and escapes (`''`, `N''`, `[ ]` with `]]`, `""`, SQLite backticks), nested and unclosed comments, brackets, `;WITH`, CTEs, `ORDER BY` in brackets or window functions, `OPTION` / `FOR XML`, the paging maths, parameter reuse between the count and page queries, and nulls.
* **Other utilities:** `CreateGuid`, `GetDelimitedIdentifier`, `DoesDatabaseExistAsync`, the translator plugin registration, the `Match` translator and the SQLite stemming alias lookup.
* **NOCASE replacement:** the `KeepCollation` interceptor didn't break or change any query tried; NULLs, trailing spaces, sort order, `lower` / `upper` with surrogate pairs, `nocase_instr` positions, LIKE escapes and backtracking, `Replace` with an empty search, and the once per connection registration.
* **Docs and package:** every class, method and test named in CLAUDE.md exists; every public API change since 6.0.0.16 has a ChangeLog entry; the DefaultDocumentation output is complete; the package has the right id, version, licence, ReadMe, XML docs and dependencies.
* **Tests:** every test has a three part name, a matching DisplayName and the documented region layout, and none use `async void` or static mutable state.

#### Bugs


#### Documentation

20. **The ReadMe has no 7.0.0.0 upgrade notice for the biggest breaking changes** (medium, read).
    * **Why:** the only 7.0.0.0 notice is for `IsUniqueConstraintException`. Callers will also hit: the `WithTableHints` signature change (every call stops compiling); `UseCaseInsensitiveCollation` now needing SQL Server 2019 and giving collation conflicts on existing databases; `REINDEX NOCASE` on SQLite; and the `CaseInsensitivity` namespace move.
    * **Fix:** a short "Upgrading to 7.0.0.0" section, one line each, pointing to the ChangeLog.

#### Tests

25. **`ServiceRegistration_UseExecuteUpdateExtensions_RegistersOneStatePerContext` can't fail** (high, read).
    * **Why:** `Context.OnConfiguring` calls `EnableServiceProviderCaching(false)`, so every context gets its own service provider, and the two states would differ even if `ExecuteUpdateState` were a singleton. No test runs two contexts on one shared provider, so a state leak between contexts would go unnoticed.
    * **Fix:** build both contexts from one set of options with caching on, and add a test that interleaves two contexts' GetRows calls.
26. **A database that's turned off makes some tests fail instead of being inconclusive** (medium-high, reproduced with an empty connection string variable).
    * **Why:** when `OpenDatabaseAsync` (or `ExecuteSqlAsync`) runs inside an `Assert.Throws*` lambda, its `Assert.Inconclusive` is caught as the wrong exception.
    * **Tests:**
      * SQL Server off: `UseSqliteNoCaseReplacement_SqlServer_ThrowsUnsupportedDatabaseTypeException`, `UseMatchExtensions_SqlServer_ThrowsUnsupportedDatabaseTypeException`;
      * SQLite off: `UseTableHintExtensions_Sqlite_...`, `UseCaseInsensitiveCollation_UnsupportedDatabaseType_...`, `SetStemmingTable_NullOrEmptyTableName_...`, and `SqliteNoCaseFunctionsTests` `NoCaseLike_InvalidEscape` / `PatternTooLong` / `NoCaseTrim_OneArgument`.
    * **Fix:** get the connection string before the assert; the two SQL Server tests don't need a server, so give them a dummy connection string.
27. **`SqliteSqlServerEquivalenceTests` loses its SQLite coverage when SQL Server isn't available** (medium, read).
    * **Why:** `ClassInitializeAsync` opens SQL Server, so all 110 rows are skipped or fail without it, though some SQLite behaviour is only tested there (kana type, decomposed accents, width for trim / replace / startswith / LIKE, `[` in startswith).
    * **Fix:** move those rows into the SQLite only classes, or run the SQLite half on its own.
28. **The test `Context` always calls `UseFreeTextSearchExtensions()`** (medium, read).
    * **Why:** on SQLite this installs the custom query generator and the FreeText plugin for every test, so if `UseExecuteUpdateExtensions()` or `UseSqliteNoCaseReplacement()` stopped installing what they need, nearly all SQLite tests would still pass. It also means the "Match first" row of `Match_WithOtherTranslations_TranslatesAll` never registers Match first.
    * **Fix:** make FreeText opt in through a `Context` parameter.
29. **Tests that only generate SQL open a real database** (medium, read).
    * **Why:** `TableHintsTests` (`EmptyTableHints`, `NullTableHint`, `EachTableHint` with 28 rows, `MultipleTableHints`, `SqlGeneratedAgain`), `GetDatabaseType_DbContextOptions`, `ServiceRegistration_*` and the SQL Server rows of `GetDbContext_*` / `GetDelimitedIdentifier_*` open the database. Without SQL Server, none of the table hint SQL is tested; with it, each row drops and recreates the database and full-text catalog.
    * **Fix:** use the dummy connection string pattern already used by `WithTableHints_View_AddsHintsToView`.
30. **SQL Server test isolation** (medium-low, read).
    * **Why:** the database name is fixed (`DatabaseUtils.TestDatabaseName`), so two runs against one server (command line and Visual Studio, two branches, CI) drop each other's database. The `createNew: false` SQL Server rows (`ExecuteScalarAsync_DateTimeOffset` / `TimeSpan` / `DateOnly` / `TimeOnly` / `Enum` / `ResultWithDefaultTypeMapping` / `NullAsNullableGuid`) fail when run on their own against a server without the database.
    * **Fix:** a database name per run, and don't rely on `createNew: false` on SQL Server.
31. **Exception assertions that are too loose** (low-medium, read).
    * `Assert.ThrowsAsync<Exception>` plus `IsInstanceOfType` lets an `ArgumentException` row pass with `ArgumentNullException` or `ArgumentOutOfRangeException`: the `Execute{Insert,NonQuery,Query,Scalar,PagedQuery}Async_*StringSql*` tests, `ExecutePagedQueryAsync_InvalidOrUnpageableSql_Throws`, `SqlDialectTests.Analyse_InvalidOrUnpageableSql_Throws` and the four `GetDelimitedIdentifier_*InvalidName` tests. Compare `e.GetType()` exactly, as the FreeText and TableHints tests do.
    * `ExecutePagedQueryTests` lines 134, 152, 172 and 192: use `ThrowsExactlyAsync<ArgumentOutOfRangeException>`.
    * `IsUniqueConstraintException_SqlOtherDatabaseError_ReturnsFalse` / `EfCoreOtherDatabaseError_ReturnsFalse` accept any database error, so they'd pass if the SQL broke; assert the NOT NULL error code (SQLite 1299, SQL Server 515).
32. **The GetRows happy path tests check the returned rows but not the table** (low-medium, read).
    * `ExecuteDeleteGetRowsAsync_Where_...` doesn't check the rows are gone and the others are left; `ExecuteUpdateGetRowsAsync_Where_...` doesn't check the stored values or that other rows are untouched; `ExecuteInsertGetRowAsync_Setters_...` doesn't check the row was stored.
    * `ExecuteDeleteGetRows` has no "fails, then the state is cleared" test, unlike Update and Insert.
33. **Smaller test problems** (low, read).
    * `ExecuteInsertAsync_SqliteInsertIgnored_ReturnsDefault` relies on connection pooling to reuse the connection; with `Pooling=False` it would pass against the old bug. Open the connection first.
    * `NoCaseLike_ManyWildcardsNoMatch` / `LongestAllowedPattern` use `[Timeout(..., CooperativeCancellation = true)]`, but `SqliteUnicodeMethods.Like` never sees the token, so a slow regression would hang the run rather than time out.
    * `DoesDatabaseExistAsync_DatabaseMissing` (SQLite) uses a relative `NonExistent.db` instead of a file in `TestTempDirectory`.
    * `SqliteNoCaseFunctionsTests.cs:65`, the "nocase_like with an escape character" row, expects 0 from both functions, so it can't show a case difference.
34. **Test names and stale text after the rename** (low, read).
    * `BuildCountSqlAndBuildPagedSql_SqlServerTop_ThrowsNotSupportedException` only tests `BuildPagedSql` since TODO 24; rename it.
    * `ExecutePagedQueryAsync_PageAfterLast_ReducesPageToLast` and `..._PageAfterLast_ReturnsLastPageRows` have the same scenario and DisplayName, and the first is a subset of the second; merge them.
    * Two classes are called `ExecuteInsertTests` (`Execute\` and `ExecuteUpdate\`), both with `ExecuteInsertAsync_*` methods; rename the raw SQL one.
    * `Translate_NoCaseColumnAfterJoin_UsesNoCaseFunctions`, `Translate_CollateNoCase_UsesNoCaseFunctions` and `Translate_MethodOnMethodResult_UsesNoCaseFunctions` only assert `nocase_instr`, where their siblings end `_UsesNoCaseInstr`.
    * Stale text: `FreeTextSearchFunctionTests.cs:133` ("SetStemming is called in CreateDatabase"), `Context.cs:108` (`GuidTable` described as "Test Table 3"), `CaseInsensitivityTests.cs:120-123` (intercepting opens; the interceptor now uses `CommandCreated`), and the typo "ExecutePagedQueryAsyncwith" at `ExecutePagedQueryTests.cs:234`.
35. **Coverage gaps that matter** (low-medium, read).
    * The public `UseSqliteNoCaseReplacement(this SqliteConnection)` overload is never called directly: no null guard test, no use without EF Core, no open / close / reopen test.
    * The NOCASE subquery wrapping is only tested for `FirstOrDefault`, `Max` and `Min`, not `First`, `Single...`, `Last...` or `ElementAt...`, nor the `SelectMany` and projection cases CLAUDE.md says were checked.

#### Package

36. **Package metadata gaps** (low, read).
    * **Why:** the nuspec's `<repository>` has a commit but no URL, there's no symbols package (so the SourceLink data goes nowhere), and there are no release notes.
    * **Fix:** add `PublishRepositoryUrl`, `IncludeSymbols` with `SymbolPackageFormat` `snupkg`, and `PackageReleaseNotes` (a link to the ChangeLog) to Directory.Build.props, and build the release package with `-p:ContinuousIntegrationBuild=true`.

#### Back burner

7. **The NOCASE replacement probably doesn't match SQL Server for ß, æ and œ** (medium; SQLite side reproduced, SQL Server not run).
   * **Why:** .NET's ICU comparison treats `'ß'` and `'ss'` (and `'æ'` / `'ae'`, `'œ'` / `'oe'`) as different, so `'straße' = 'STRASSE' COLLATE NOCASE` is false and `nocase_instr('Straße x', 'SS')` is 0. SQL Server's Latin1_General collations are understood to treat ß as ss, which also affects unique indexes; æ and œ are less certain.
   * **Fix:** add these rows to `NoCaseCollation_Compare_MatchesSqlServerCollation` and `NoCaseInstr_Search_MatchesSqlServerCharIndex` and run them on SQL Server. If they differ, document it, or expand these characters before comparing (which changes the index order, so needs `REINDEX NOCASE`).
