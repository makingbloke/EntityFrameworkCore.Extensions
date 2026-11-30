### TODO - Solution review (30 November 2026, fifth review)

These came from a fifth review of the whole solution, on `Development` at 1b880cd, after every item from the fourth review had been fixed. Every file in the library, the test project, the docs and the build and package files was read. SQL Server was available this time, so the SQL Server tests were run too.

Each item gives its severity and how it was checked:
* **reproduced**: run against the database, in a scratch app outside the repo or by running the tests;
* **read**: found by reading the code;
* **not run**: found by reading the code and the database's documented rules, without running it.

Checked and found fine, so these don't need looking at again:
* **Build and tests:** the build has no warnings, and the Documentation folder is up to date (the build left `git status` clean). With both databases on, 1396 tests ran: 1395 passed, 1 failed (item 77) and none were skipped. Every text file has CRLF endings (the generated Documentation files, `.gitattributes`, `.gitignore` and `DefaultDocumentation.json` have no BOM; the Documentation files have been generated without one since 089b5be removed the BOM build step).
* **Probes that worked (SQLite):** `ExecuteUpdateGetRowsAsync` and `ExecuteDeleteGetRowsAsync` with a `Where` through a navigation (updated / deleted and returned the right rows), and `EF.Functions.Collate(parameter, "NOCASE")` followed by `Trim('x')` or `Contains("é")` with `UseSqliteNoCaseReplacement`.
* **Not the library:** a setter whose value is read through a navigation (`SetProperty(c => c.Name, c => c.Parent.Name + "!")`) fails in EF Core 11's own `ExecuteUpdateAsync` ("could not be translated", inner `ArgumentException` about a `TransparentIdentifier`), with or without the library's extensions.

#### Bugs

72. **`ExecutePagedQueryAsync` reads its parameters more than once** (low, read).
    * **Why:** `ExecuteMethods.ExecutePagedQueryAsync` copies `parameters` into `pageParameters` (`ExecuteMethods.cs:97`) and passes the original sequence to `ExecuteScalarAsync` for the count query on every attempt of its loop (line 116), which reads it again. A sequence that is evaluated each time it is read (such as a LINQ query) is evaluated two or more times, so the count and page queries can get different values. 7.0.0.0 fixed the same problem in `WithTableHints`, `Index` and `ForceSeek` (ChangeLog line 68).
    * **Fix:** read them once at the start (`object?[] parameterValues = [.. parameters];`) and use that for both queries.
73. **Small code tidy-ups** (nit, read).
    * `ExecuteUpdateExtensions.cs:27`: `public static partial class ExecuteUpdateExtensions` has no other part.
    * `FreeTextSearchDbFunctionsExtensions.cs:147`: `[CallerMemberName]string` has no space; `MatchDbFunctionsExtensions.cs:54` has `[CallerMemberName] string`.
    * `.editorconfig:279-282` repeat the four `dotnet_naming_style.pascal_case.*` lines at 274-277.

#### Documentation

74. **On SQL Server, a result with more than one unnamed column can't be read, which isn't documented** (low, reproduced on SQL Server).
    * **Why:** SQL Server gives every column without a name the name `""`, so two unnamed columns have the same name, which EF Core's `SqlQueryRaw` can't read (`ArgumentException` "An item with the same key has already been added. Key: "). On SQLite each unnamed column is named after its expression, so they're different. The `ExecutePagedQueryAsync` remarks only mention unnamed columns alongside `*` / `table.*`, and CLAUDE.md's "A result with two columns of the same name can't be paged on either database" doesn't say that unnamed columns count as having the same name. `ExecuteQueryAsync` has the same limit (it's EF Core's).
    * **Fix:** add a sentence to the remarks of both `ExecutePagedQueryAsync` overloads (regenerate the documentation) and to CLAUDE.md, e.g. that on SQL Server at most one column can be unnamed.
75. **ReadMe code sample out of date** (low, read).
    * `ReadMe.md:58` and `61` quote `OnModelCreating` "from Context.cs" with "Setup the model" and "non stemming", which 7de75e4 corrected in `Context.cs` to "Set up the model" and "non-stemming".
    * `ReadMe.md:19` ends with a space ("Entity Framework Core v11. ").
76. **Typos in older ChangeLog entries** (nit, read; released history, so optional).
    * Line 124 (6.0.0.15): "Corrected error the `NonRelationalDatabaseCheck` in UtilityExtensions was exposed as public when, it should have been private."
    * Line 171 "6.0.0,4" → "6.0.0.4"; line 208 "simplifed" → "simplified"; line 268 "convienience" → "convenience"; line 359 "existance" → "existence".
    * Lines 313 and 317 are both "Version 2.0.0.4" (18th March and 17th January 2023); the later one is presumably 2.0.0.5.

#### Tests

77. **A SQL Server test fails: `ExecutePagedQueryAsync_UnnamedColumn_ReturnsPage`, row "UnnamedColumn sqlserver WITHIN GROUP"** (medium, reproduced with SQL Server).
    * **Why:** the row at `ExecutePagedQueryTests.cs:642` was added in 1e16b80, when there was no SQL Server to run it. Its SQL has two unnamed columns (`STRING_AGG(...) WITHIN GROUP (...)` and `COUNT(*)`), so the page query fails (item 74); the count query, `AS t (c1, c2, c3)`, works. It's the only failing test. Its database, `DotDocEFCoreTests_ExecutePagedQueryAsync_UnnamedColumn_ReturnsPage_#13`, was kept.
    * **Fix:** give `STRING_AGG` an alias (`... WITHIN GROUP (ORDER BY Id) AS Ids, COUNT(*)`), which still checks that the column count goes past `WITHIN GROUP`; then drop the kept database.
78. **Tests that open a database they don't need** (low, read).
    * `UseCaseInsensitiveCollationTests.cs:456` (`UseCaseInsensitiveCollation_SqliteNonStringProperty_SetsNoCaseOnlyOnText`, only reads the design-time model), `FreeTextSearchFunctionTests.cs:128` (`GetStemmingTable_StemmingTableSet_ReturnsTableName`, only reads the model) and `ExecutePagedQueryTests.cs:431` (`ExecutePagedQueryAsync_InvalidOrUnpageableSql_Throws`, where the SQL is rejected before anything runs, as in `ExecuteInsertAsync_SqlServerUnclosedBlockComment_ThrowsArgumentException`, which uses the dummy connection string).
    * **Fix:** `new Context(databaseType, DatabaseUtils.GetDummyConnectionString(databaseType))`.
79. **Tests that rely on connection pooling for "the same connection"** (low, read).
    * `ExecuteInsertAsync_SqliteUpsertInserts_ReturnsNewId` (`ExecuteInsertRawSqlTests.cs:301`) and `ExecuteScalarAsync_SqliteUpsertWithReturning_ReturnsRowId` (`ExecuteScalarTests.cs:535`) say "after another insert on the same connection", but don't open the connection first, so without pooling the earlier insert would be on another connection and a returned earlier rowid couldn't be caught.
    * **Fix:** open the connection first, as `SqliteInsertIgnored` and `InsertSelectInsertsNothing` do (item 67).
80. **Missing tests** (low, read).
    * The GetRows methods with a join: no test runs `ExecuteUpdateGetRowsAsync` or `ExecuteDeleteGetRowsAsync` with a `Where` through a navigation, which EF Core writes as `UPDATE ... FROM` / a join and the generators write with their multi-table code (SQLite's `LiftPredicate` in `GenerateUpdateGetRows`, SQL Server's `FROM` list after `OUTPUT`). It worked in a SQLite probe; SQL Server wasn't tried.
    * `ExecuteUpdateGetRowsTests` has no `TphDerivedType` or `SharedTypeEntity` test (`ExecuteDeleteGetRowsTests` has both). The update's derived type path is only reached through the upsert tests, and the shared type path only through the delete.
    * `DatabaseTypeTests` has no test of `GetDatabaseType(DatabaseFacade)` with an unsupported provider (which returns `null`); the `MigrationBuilder` and `DbContextOptions` overloads have one.
81. **Test code that doesn't follow the conventions** (low, read).
    * `GetDelimitedIdentifierTests.cs:156-161` and `326-331`: the DisplayNames ("NameSchemaWithNoSchema Sqlite - Null") use the literal Sqlite / SqlServer and " - "; the convention gives `$"NameSchemaWithNoSchema {DatabaseTypes.Sqlite} Null"`.
    * `SqliteNoCaseTranslatorTests.cs:1244`: `OpenNavigationDatabaseAsync`'s `useCaseInsensitiveCollation` parameter is always `true` (its five callers leave it out); remove it, as item 68 did for `ExecuteSqlAsync`'s `useNoCaseReplacement`.
    * Parameters given a `null` data row are declared `string` rather than `string?` (`SqlDialectTests.cs:29` and `UnsupportedDatabaseTypeExceptionTests.cs:78` use `string?`): `UseCaseInsensitiveCollationTests.cs:94`; `ExecuteInsertRawSqlTests.cs:102`, `ExecuteNonQueryTests.cs:97`, `ExecutePagedQueryTests.cs:107`, `ExecuteQueryTests.cs:99`, `ExecuteScalarTests.cs:98`; `FreeTextSearchFunctionTests.cs:88`; `TableHintsTests.cs:946`, `1001`, `1019` (`IEnumerable<string>?` for the first and last); `GetDelimitedIdentifierTests.cs:44`, `118`, `162`, `214`, `285`, `332`.
    * `FreeTextSearchFunctionTests.cs:212-220`: the `Assert.ThrowsExactlyAsync` has no `.ConfigureAwait(false)`, unlike every other await in the tests.
    * The `GetCustomTags` helper is the same in `ExecuteUpdateQueryCacheTests.cs:535` and `TableHintsTests.cs:1141`; it could be one shared helper.
    * ARRANGE / ACT / ASSERT comments: `UseCaseInsensitiveCollation_DifferentCase_Matches` (`UseCaseInsensitiveCollationTests.cs:116-134`) has the query under ASSERT, and `Constructor_Default_HoldsNoCall` (`ExecuteUpdateStateTests.cs:50`) has no ARRANGE.
82. **Test comments out of date, and typos** (low, read).
    * `CustomQueryGenerators\CustomQueryGeneratorExtensionsTests.cs:21-23`: "The database specific RETURNING / OUTPUT clause checks that use it are private to the query generators". Since 0c8aefa (item 55) the check is `CustomQueryGeneratorExtensions.ThrowIfReturningClauseNotUsed`, in the class under test, and it doesn't use `GetEntityType`.
    * `SqliteNoCaseTranslatorTests.cs:1184`: `GetResultAsync`'s summary says "a query from GetMethodQuery", but it also reads `GetArgumentQuery`'s.
    * `DatabaseTypeTests.cs:55`: the `MigrationBuilder` variable is called `database`. `DatabaseTypeTests.cs:97`: `GetDatabaseType_DbContextOptions_ReturnsDatabaseType` calls `UseCaseInsensitiveCollation`, which the test doesn't need.
    * `Model\GuidTable.cs:11`: the summary is "Test Table."; give it its own name, as `UnsharedFreeText` was given (item 70).
