### TODO - Solution review (30 November 2026)

These came from a fourth review of the whole solution, on `Development` at aba475e, after every item from the 29 November review had been fixed. Every file in the library, the test project, the docs and the build and package files was read.

Each item gives its severity and how it was checked:
* **reproduced**: run against SQLite, in a scratch app outside the repo or by running the tests;
* **read**: found by reading the code;
* **not run**: SQL Server only. There was no SQL Server for this review, so it comes from reading the code and SQL Server's documented rules.

Checked and found fine, so these don't need looking at again:
* **Build and package:** the build has no warnings (with NU1507, from this machine's two NuGet sources, not treated as an error); the Documentation folder is up to date; the package has the right metadata and contents; every text file has a BOM and CRLF endings.
* **Tests:** with SQL Server turned off, 1042 passed, 0 failed and 272 skipped (every SQL Server row inconclusive). Every SQL Server data row has a unique DisplayName, every test name has three parts, the region layout is right everywhere, no test is `async void`, and cancellation tokens come from `TestContext`.
* **ExecuteUpdate:** the SQL each generator writes, the tags, the state lifecycle, brace escaping, the upsert transaction and execution strategy, and the table hint keys.
* **Tokenizer and paging:** quotes, comments, parameters, `WITH` / `XMLNAMESPACES`, `ORDER BY` and trailing clauses, the paging maths, and the `ORDER BY (SELECT NULL)` / `ORDER BY 1` choice.
* **Other utilities:** `ExecuteScalarAsync`, `CreateGuid`, `GetDbContext`, `IsUniqueConstraintException`, `DoesDatabaseExistAsync`, `GetDelimitedIdentifier`, translator plugin registration, `DatabaseType`, and the FreeText / Match translators.
* **NOCASE replacement:** the `SqliteUnicodeMethods` functions (LIKE, instr, replace, trim, surrogate pairs, NULLs, the length limit), `GetMethodCollation`, the registration interceptor, the globalization-invariant check, and `UseCaseInsensitiveCollation`.

#### Bugs

46. **The new column count stops at the `GROUP` of `WITHIN GROUP`, so a query that worked before ea4e36c now fails on SQL Server** (high, count reproduced; SQL Server error not run).
    * **Why:** `IsSelectListEnd` (`SqlDialect.cs:544-548`) takes any top level `GROUP` as the end of the select list, and the `GROUP` of `WITHIN GROUP (ORDER BY ...)` is at the top level.
    * **Example:** `SELECT Name, STRING_AGG(Code, ',') WITHIN GROUP (ORDER BY Code) AS Codes, MAX(Id) AS MaxId FROM T GROUP BY Name` counts 2 columns for 3, so the count query's `AS t (c1, c2)` fails with Msg 8158. `WINDOW` isn't reserved in SQL Server, so a column or alias called `Window` ends the list early too.
    * **Fix:** only end the list at `GROUP` followed by `BY`, and at `WINDOW` followed by `name AS (`; add `SelectList` rows for both to `SqlDialectTests`.
47. **The GetRows methods fail for an entity type with an `AutoInclude()` navigation** (medium, reproduced).
    * **Why:** `ReadEntityRowsAsync` (`ExecuteUpdateExtensions.cs:528-538`) ignores query filters but not auto-includes, so EF Core joins the navigation onto the `FromSqlRaw` and refuses to compose over the non-composable statement. Nothing is changed, but the `InvalidOperationException` ("'FromSql' or 'SqlQuery' was called with non-composable SQL...") isn't documented.
    * **Fix:** add `.IgnoreAutoIncludes()` beside `.IgnoreQueryFilters()` (checked: the row is returned and deleted), and add a test.
48. **With `UseSqliteNoCaseReplacement`, a global query filter loses NOCASE for `??`, concatenations, conditionals and subquery values** (medium, reproduced).
    * **Why:** EF Core adds `HasQueryFilter` filters during navigation expansion, after `SqliteNoCaseQueryExpressionInterceptor.QueryCompilationStarting` has run, so they're never wrapped in `KeepCollation`. String methods in a filter are still translated.
    * **Example:** `HasQueryFilter(e => (e.Other ?? "x") == "ABC")` with `Other` NOCASE and holding `"abc"` gives `WHERE COALESCE("i"."Other", 'x') = 'ABC'` and a count of 0; the same `Where` gives 1, as does SQL Server.
    * **Fix:** at least document it on `UseSqliteNoCaseReplacement` (workaround `EF.Functions.Collate(..., "NOCASE")`) and add a test; a full fix would wrap the expressions after navigation expansion (e.g. a query translation preprocessor).
49. **The SQL Server count query still fails (Msg 8155) for an unnamed column when the columns can't be counted** (medium, SQL reproduced; SQL Server error not run).
    * **Why:** with no `ColumnCount` there's no column list. That's the case for a select list with `*` (`SELECT *, COUNT(*) OVER () FROM T`) and for a query that starts with a bracket (`(SELECT TestField, COUNT(*) FROM T GROUP BY TestField) UNION ALL (SELECT 'x', 1)`).
    * **Fix:** for a query starting with `(`, count the select list of the first SELECT inside the brackets; `*` with an unnamed column stays a limitation (see item 57 for the ChangeLog sentence).
50. **The inserts accept a `Where` that only tests the discriminator, and ignore it** (medium, reproduced).
    * **Why:** `IsDiscriminatorFilter` (`CustomQueryGeneratorExtensions.cs:125-151`) accepts any `=` / `IN` of the discriminator column against constants, not just EF Core's own filter for the entity type.
    * **Example:** `Set<Animal>().Where(a => a is Dog).ExecuteInsertAsync(...)` inserts an Animal instead of throwing; `Set<Animal>().Where(a => a is Dog && a.Name == "Rex").ExecuteUpsertGetCountAsync(...)` inserts a new Animal on every call, as the update never matches it.
    * **Fix:** accept the predicate only when its constants are exactly the discriminator values of `entityType.GetDerivedTypesInclusive()`.
51. **TPT inserts and upserts give a misleading message, and the upsert's failure depends on the data** (low-medium, reproduced).
    * **Why:** only `ExecuteInsertGetRowAsync` and `ExecuteUpsertGetRowsAsync` reject TPT up front. `Set<Dog>().ExecuteInsertAsync(...)` with TPT throws "must be called on the table itself without Where...", and `ExecuteUpsertGetCountAsync` works while a row matches and throws that message (naming `ExecuteInsertAsync`) when none does, as abstract types did before TODO 38.
    * **Fix:** in `GetInsertEntityTypeName`, reject an entity type whose rows span more than one table (TPT) with a clear message naming the caller's method; a TPC leaf type has one table and stays allowed.
52. **`"ABC".IndexOf(e.Grade, 1)` on a NOCASE char column throws a `FormatException`** (low, reproduced).
    * **Why:** `TranslateIndexOfWithStartIndex` (`SqliteNoCaseTranslator.cs:253-264`) infers the char column's type mapping for the string constant in `substr` ("String must be exactly one character long"). EF Core's own translation runs. It matters now that `UseCaseInsensitiveCollation` puts NOCASE on char properties.
    * **Fix:** leave a char argument out when inferring the type mapping (`InferTypeMapping(instance, search.Type == typeof(char) ? null : search)`), as `ApplyArgumentTypeMapping` already does; the same is safe in `NoCaseInstr`, `BoolFunction` and `TranslateReplace`.
53. **`Trim(new char[0])` on a NOCASE column loses NOCASE, unlike `Trim()`** (low, reproduced).
    * **Why:** `TranslateTrim` only accepts a non-empty `char[]` (line 431), so an empty one, which means "trim white space" in .NET, falls through to EF Core's `trim(x)` without `COLLATE NOCASE`: `e.Name.Trim(new char[0]) == "BODY ÉCOLE"` gives 0, `Trim()` gives 1.
    * **Fix:** treat an empty `char[]` constant like no arguments.
54. **`UnsupportedDatabaseTypeException.ParamName` names an internal parameter** (low, read).
    * **Why:** on an unsupported provider, `ExecuteInsertAsync` and `ExecutePagedQueryAsync` throw with `ParamName = "databaseType"` (from `ExecuteMethods.GetLastInsertId` and `SqlDialect.For`), but their parameter is `database`. `CreateGuid` and the `Use...` methods already use the public name.
    * **Fix:** check the provider in the public methods (or `ExecuteMethods`) first and throw `new UnsupportedDatabaseTypeException(nameof(database))`.
55. **The upserts' error messages name the inner method** (low, reproduced).
    * **Why:** the generators' messages use the method that generated the SQL, so `ExecuteUpsertGetRowsAsync` on a table with `UseSqlReturningClause(false)` says "ExecuteUpdateGetRowsAsync requires the RETURNING clause..." (pinned by `ExecuteUpsertGetRowsTests.cs:367/411`), after a transaction has been started.
    * **Fix (optional):** check the RETURNING / OUTPUT setting up front in the upserts, with the upsert's own name.

#### Documentation

56. **CLAUDE.md is out of date in four places** (medium, read).
    * Line 51: the GetRows methods re-run the captured SQL with `FromSqlRaw` on the entity type's `DbSet` (the root type's for a derived type), not `SqlQueryRaw`.
    * Line 42: "(interceptor, translator provider, query generator)" should say "translator plugin".
    * Line 90: `UseCaseInsensitiveCollation` now puts NOCASE on every property stored as text (string, char, or value-converted to string), including complex type properties but not JSON ones, that has no collation yet, not "every string property".
    * `NavigationParent` / `NavigationChild` are said to be added to the model only in the `SqliteNoCaseTranslatorTests` ones; `ExecuteDeleteGetRowsTests.cs:166` and `TableHintsTests.cs:736` add them too.
57. **The 7.0.0.0 ChangeLog has entries for bugs that only existed during this release** (medium, read against 6.0.0.16, 2bdec06).
    * Line 82 (`WITH ... INSERT ... SELECT` run twice): 6.0.0.16 threw before running anything; delete it (line 66 already covers non-SELECT SQL).
    * Line 83 (`;WITH` threw "The SQL must contain a single statement"): that message didn't exist in 6.0.0.16; delete it, or fold `;WITH` into line 66.
    * Line 93 (`EF.Functions.Like` allocating 270 KB a row): 6.0.0.16 had no `nocase_like`; delete it.
    * Line 61: the `lower` / `upper` and "no such function: nocase_instr" clauses describe 7.0.0.0 only functions; reduce it to `NOCASE` only ignoring the case of ASCII letters.
    * Line 86: the two sentences about the upserts' `HoldLock` / `UpdLock` hints describe hints added in 7.0.0.0 (line 15); remove them.
    * Line 66: "Queries with a column that has no name ... can be paged on SQL Server too" describes a change to a change (6.0.0.16 didn't wrap the query); remove it.
58. **Two ChangeLog breaking changes aren't marked** (medium, read).
    * Line 58: with a retrying execution strategy, `ExecuteScalarAsync`, `ExecuteInsertAsync` and `ExecutePagedQueryAsync` inside a `BeginTransaction` transaction now throw an `InvalidOperationException`; this worked in 6.0.0.16. Make it its own ** Breaking Change ** entry.
    * Line 66: SQL that isn't a SELECT used to throw an `InvalidOperationException` ("Unable to split query"); it now throws a `NotSupportedException` (or an `ArgumentException` for malformed SQL). Mark it, as line 94 is for `GetDelimitedIdentifier`.
59. **Other ChangeLog fixes** (low, read).
    * `** Breaking Change **` has spaces inside the asterisks, so it doesn't render bold (25 places in 7.0.0.0 and one in 6.0.0.13); older entries use `**Breaking Change**`.
    * Line 69 ("The `Match` function now tells EF Core that a NULL search text gives a NULL result") describes the implementation; give the symptom or drop it.
    * Line 25 says `REINDEX`; everywhere else says `REINDEX NOCASE`.
    * Line 106: "UTF8" → "UTF-8".
60. **XML docs that are missing something or wrong** (medium-low, read).
    * The `FreeTextSearch` overloads and `Match` only document the `InvalidOperationException` for calling them directly. When the query is translated they also throw if `propertyReference` isn't a property mapped to a column, if `useStemming` / `languageTerm` isn't a constant or variable, or (SQLite, `useStemming: true`) if the column's table has no stemming table or more than one.
    * `UseSqliteNoCaseReplacement(DbContextOptionsBuilder)`: the remarks don't say a connection that isn't a `SqliteConnection` (e.g. a profiling wrapper) throws an `InvalidOperationException` on its first command, or that a NOCASE value returned by `First` / `FirstOrDefault` / `Single...` / `Last...` / `ElementAt...` / `Min` / `Max` inside a query keeps NOCASE. Bullet 4 and the `KeepCollation` `<returns>` say "a NOCASE operand"; the code needs every operand with a known collation to be NOCASE.
    * `WithTableHints` `<returns>` (`TableHintExtensions.cs:54`): "An instance of the TSource with the table hints applied" → "The query, with the table hints added (unchanged on SQLite or a non-relational provider)."
    * `ExecutePagedQueryAsync` (`ExecuteExtensions.cs:142/170`): the `NotSupportedException` list leaves out `FOR BROWSE`, which is also rejected.
61. **ReadMe fixes** (low, read).
    * Line 51: FTS5's porter tokeniser only strips suffixes, so searching for swim finds swims and swimming, not swam or swum; also "a FTS table" → "an FTS table" and "content less" → "contentless".
    * Line 19: ".Net 11.0" → ".NET 11". Line 55: "from ModelCreating" → "from OnModelCreating".
62. **Library comments out of date with the code** (low, read; the IsPrefix one reproduced).
    * `ExecuteUpdateState.cs:64`: "SqlQueryRaw" → "FromSqlRaw", and missing "to" ("Escape any curly braces, to stop FromSqlRaw treating them as parameter placeholders."); line 58 summary "Set the Query Result." → "Set the captured SQL and parameters."
    * `ExecuteUpdateInterceptor.cs:13` and `:32`: only the GetRows methods and `ExecuteInsertGetRowAsync` are captured, not "ExecuteDelete / ExecuteInsert and ExecuteUpdate"; "while a ...GetRows method is running" → "while a GetRows / GetRow method is running".
    * `SqliteUnicodeMethods.IsLikeEndMatch` (lines 540-541): "IsPrefix never matches a literal of ignorable characters only" is wrong (it matches with a length of 0; the result is still right, as the compare at the end of the value catches it).
    * `SqliteNoCaseTranslator` `MethodTranslation`'s `Translate` param (lines 646-647): "one of them already found to have the NOCASE collation" no longer matches `GetMethodCollation`.
63. **Library typos** (low, read).
    * `SqlServerCustomQueryGenerator.cs:417`: "The action to perform on each action." → "...on each item."
    * `TableHintsBuilder.cs:137`: "...the same name and schema so, ensure we only add hints once." → "...the same name and schema, so ensure we only add hints once."; line 119: "Null table hints values" → "Null table hint values".
    * `SqliteUnicodeFunctionNames.cs:11-12`: "In SQLite collation and function names are case insensitive but, the standard seems to be..." → "In SQLite, collation and function names are case insensitive, but the standard seems to be...".
    * `SqliteUnicodeMethods.cs:511`: "Mismatch, with no earlier % (...) there's no other way to match." → "Mismatch: with no earlier % (...), there's no other way to match."
    * `FreeTextSearchExtensions.cs:31`: "Use the Free Text Extensions." → "Use the Free Text Search Extensions."
    * `FreeTextSearchDbFunctionsExtensions.cs:20`: "The MethodInfo for the extension Methods." → "The MethodInfo values for the extension methods."; `MatchDbFunctionsExtensions.cs:19`: "values" → "value".
    * `UniqueConstraintExtensions.cs:36`: "is a unique constraint violation else, false" → "is, or contains, a unique constraint violation; otherwise, false".
    * `GetDbContextExtensions.cs:58`: `cref="IQueryable{TSource}"` → `cref="IQueryable"` (the parameter isn't generic); `PagedQueryResult.cs:17`: `PagedQueryResult{Source}` → `{TSource}`.
    * `SqliteFreeTextSearchTranslator.cs:48`: "...has no stemming table set." → "...has no stemming table set, or more than one."
    * `SqlServerFreeTextSearchTranslator.cs:15` and its plugin (line 10): "SqlServer" → "SQL Server"; `SqliteNoCaseTranslator.cs:541`: "Linq" → "LINQ".

#### Tests

64. **A SQLite test fails instead of being inconclusive when SQLite is turned off** (medium, reproduced with both databases off).
    * **Why:** `UseSqliteNoCaseReplacement_ConnectionOpenedSynchronously_RegistersReplacements` (`CaseInsensitivityTests.cs:126-137`) calls `OpenDatabaseAsync(...).Result`, which wraps the `AssertInconclusiveException` in an `AggregateException`.
    * **Fix:** make the test async and await `OpenDatabaseAsync`, keeping the query itself synchronous (on SQLite `createNew: false` runs no commands).
65. **Tests that hard code a SQLite connection string** (medium-low, reproduced).
    * `CaseInsensitivityTests.cs:273-275` (`ConnectionOpenedBeforeEfCore`), `:355` (`WrappedConnection`) and `:295` (`OpenConnectionFromSetDbConnection`) use `"Data Source=..."` directly, so they ignore `DOTDOC_EFCORE_TESTS_SQLITE`; the first two still ran with SQLite turned off.
    * **Fix:** `DatabaseUtils.GetSqliteConnectionString(dataSource)` / `GetSqliteConnectionString(":memory:")`, outside any `Assert.Throws*` lambda.
66. **Tests that open a database they don't need** (low, read).
    * `ExecuteUpdateStateTests.cs:202` (`ServiceRegistration_NoUseExecuteUpdateExtensions_HasNoState`, only resolves a service), `TableHintsTests.cs:234` (`WithTableHints_Sqlite_LeavesQueryUnchanged`, only `ToQueryString`) and `CreateGuidTests.cs:68` (`CreateGuid_SingleCall_ReturnsValidGuid`, only reads the provider name).
    * **Fix:** `new Context(databaseType, DatabaseUtils.GetDummyConnectionString(databaseType))`.
67. **Tests that can't fail, or check too little** (low, read).
    * `Translate_NoUseSqliteNoCaseReplacement_TranslatesNothing`: the ToLower / ToUpper rows (`SqliteNoCaseTranslatorTests.cs:220-221`) only assert no `nocase_`, which the translated SQL (`lower(...) COLLATE "NOCASE"`) never has; also assert no `COLLATE`.
    * `ExecuteUpsertGetRowsTests.cs:137-145` and `192-200` (existing rows): add `Assert.HasCount(count, rows, ...)`.
    * `ExecuteInsertAsync_InsertSelectInsertsNothing_ReturnsDefault` (`ExecuteInsertRawSqlTests.cs:269-287`, SQLite row) relies on connection pooling; open the connection first, as `SqliteInsertIgnored` does.
    * `ExecuteInsertGetRowTests.cs:425-426, 444`: the remark about turning the query filter off and the `.IgnoreQueryFilters()` are now redundant, as the inserts ignore query filters themselves.
68. **Missing tests** (low, read).
    * NOCASE ignores trailing spaces (`'abc'` = `'ABC '`), which matters for unique indexes; add a row (e.g. to `UseSqliteNoCaseReplacement_UniqueIndex_RejectsExpandedDuplicate`, renamed).
    * `SqliteNoCaseFunctionsTests.ExecuteSqlAsync`'s `useNoCaseReplacement` parameter (line 703) is always `true`; remove it, or add the built-in case it was meant for.
    * Tests for items 46, 47 and 48.
69. **DisplayNames that don't follow the convention** (low, read).
    * `ExecutePagedQueryTests.cs:630-641`: all 12 rows of `ExecutePagedQueryAsync_UnnamedColumn_ReturnsPage` are `$"UnnamedColumn{DatabaseTypes...}`, with no space ("UnnamedColumnsqlite GROUP BY...").
    * The `..._TptOrTpcInheritance_ThrowsNotSupportedException` rows (`ExecuteDeleteGetRowsTests.cs:618-621`, `ExecuteInsertGetRowTests.cs:509-512`, `ExecuteUpdateGetRowsTests.cs:568-571`, `ExecuteUpsertGetRowsTests.cs:812-815`) are `"TPT sqlite"` / `"TPC sqlite"`, not starting with the scenario: `$"TptOrTpcInheritance {DatabaseTypes.Sqlite} TPT"`.
70. **Test comments out of date, and typos** (low, read).
    * `Data\Context.cs:140-142`: the comment gives model-building exceptions as the only reason for `EnableServiceProviderCaching(false)`; each test's own model and query cache are the bigger reasons. Also "By the default" → "By default", line 170 "Setup the model" → "Set up the model", line 173 "non stemming" → "non-stemming".
    * `Execute\RetryOnceExecutionStrategy.cs:12`: the transient error can also come from `CommitFailingTransactionInterceptor`.
    * "SqlQueryRaw" → "FromSqlRaw": `ExecuteDeleteGetRowsTests.cs:310`, `ExecuteInsertGetRowTests.cs:379`, `ExecuteUpdateGetRowsTests.cs:350`.
    * `TableHintsTests.cs`: "SqlServerTableHint" → "SqlServerTableHints" at 940, 957, 970, 995, 1013, 1031, 1045, 1070, 1085 and the `<returns>` cref at 1110; line 1015 "The index values (names)." → "The index column names."
    * `ExecuteUpsertGetCountTests.cs:68`, `ExecuteUpsertGetRowsTests.cs:69`: "UpsertSettersBuilder" → "UpdateSettersBuilder".
    * The upsert test summaries ("Test ExecuteUpsertGet...Async update records with..." / "insert record with...", `ExecuteUpsertGetCountTests.cs:98, 151, 209, 253, 941`, `ExecuteUpsertGetRowsTests.cs:99, 149, 204, 241, 333, 376, 1073`) don't read as sentences: "...Async updating records with..." / "...Async inserting a record with...".
    * `SqliteNoCaseTranslatorTests.cs`: lines 1273-1274 and 1292-1293 say the names are upper case, but only their last word is ("Parent ÉCOLE"); the `expected` param at 57, 132 and 407 leaves out the projected methods (", otherwise the method's result").
    * `Model\FreeTextSearch\UnsharedFreeText.cs:12`: the summary starts "Free Text Entity"; every other model class gives its own name.
    * `Data\DatabaseUtils.cs:411`: "...to update the full text catalog otherwise when we query the entry just written will not be found." → "...to update the full text catalog, otherwise the entry just written won't be found when it's queried."
    * `CaseInsensitivityTests.cs:152`: "built in" → "built-in"; `FreeTextSearchFunctionTests.cs:192`: "non existent" → "non-existent"; `UnsupportedDatabaseTypeExceptionTests.cs:33`: "(string ParamName, Exception InnerException)" → "(string paramName, Exception innerException)".
