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
    * `Translate_NoUseSqliteNoCaseReplacement_TranslatesNothing`: the ToLower / ToUpper rows (`SqliteNoCaseTranslatorTests.cs:220-221`) can't fail, as the library no longer translates ToLower / ToUpper (EF Core's `lower` / `upper` are used, with or without the replacement); remove them.
    * `ExecuteUpsertGetRowsTests.cs:137-145` and `192-200` (existing rows): add `Assert.HasCount(count, rows, ...)`.
    * `ExecuteInsertAsync_InsertSelectInsertsNothing_ReturnsDefault` (`ExecuteInsertRawSqlTests.cs:269-287`, SQLite row) relies on connection pooling; open the connection first, as `SqliteInsertIgnored` does.
    * `ExecuteInsertGetRowTests.cs:425-426, 444`: the remark about turning the query filter off and the `.IgnoreQueryFilters()` are now redundant, as the inserts ignore query filters themselves.
68. **Missing tests** (low, read).
    * NOCASE ignores trailing spaces (`'abc'` = `'ABC '`), which matters for unique indexes; add a row (e.g. to `UseSqliteNoCaseReplacement_UniqueIndex_RejectsExpandedDuplicate`, renamed).
    * `SqliteNoCaseFunctionsTests.ExecuteSqlAsync`'s `useNoCaseReplacement` parameter (line 703) is always `true`; remove it, or add the built-in case it was meant for.
69. **DisplayNames that don't follow the convention** (low, read).
    * The `..._TptOrTpcInheritance_ThrowsNotSupportedException` rows (`ExecuteDeleteGetRowsTests.cs:618-621`, `ExecuteInsertGetRowTests.cs:509-512`, `ExecuteUpdateGetRowsTests.cs:568-571`, `ExecuteUpsertGetRowsTests.cs:812-815`) are `"TPT sqlite"` / `"TPC sqlite"`, not starting with the scenario: `$"TptOrTpcInheritance {DatabaseTypes.Sqlite} TPT"`.
70. **Test comments out of date, and typos** (low, read).
    * `Data\Context.cs:140-142`: the comment gives model-building exceptions as the only reason for `EnableServiceProviderCaching(false)`; each test's own model and query cache are the bigger reasons. Also "By the default" → "By default", line 170 "Setup the model" → "Set up the model", line 173 "non stemming" → "non-stemming".
    * `Execute\RetryOnceExecutionStrategy.cs:12`: the transient error can also come from `CommitFailingTransactionInterceptor`.
    * "SqlQueryRaw" → "FromSqlRaw": `ExecuteDeleteGetRowsTests.cs:310`, `ExecuteInsertGetRowTests.cs:379`, `ExecuteUpdateGetRowsTests.cs:350`.
    * `TableHintsTests.cs`: "SqlServerTableHint" → "SqlServerTableHints" at 940, 957, 970, 995, 1013, 1031, 1045, 1070, 1085 and the `<returns>` cref at 1110; line 1015 "The index values (names)." → "The index column names."
    * `ExecuteUpsertGetCountTests.cs:68`, `ExecuteUpsertGetRowsTests.cs:69`: "UpsertSettersBuilder" → "UpdateSettersBuilder".
    * The upsert test summaries ("Test ExecuteUpsertGet...Async update records with..." / "insert record with...", `ExecuteUpsertGetCountTests.cs:98, 151, 209, 253, 941`, `ExecuteUpsertGetRowsTests.cs:99, 149, 204, 241, 333, 376, 1073`) don't read as sentences: "...Async updating records with..." / "...Async inserting a record with...".
    * `SqliteNoCaseTranslatorTests.cs`: lines 1235-1236 and 1254-1255 say the names are upper case, but only their last word is ("Parent ÉCOLE"); the `expected` param at 57, 132 and 407 leaves out the projected methods (", otherwise the method's result").
    * `Model\FreeTextSearch\UnsharedFreeText.cs:12`: the summary starts "Free Text Entity"; every other model class gives its own name.
    * `Data\DatabaseUtils.cs:411`: "...to update the full text catalog otherwise when we query the entry just written will not be found." → "...to update the full text catalog, otherwise the entry just written won't be found when it's queried."
    * `CaseInsensitivityTests.cs:152`: "built in" → "built-in"; `FreeTextSearchFunctionTests.cs:192`: "non existent" → "non-existent"; `UnsupportedDatabaseTypeExceptionTests.cs:33`: "(string ParamName, Exception InnerException)" → "(string paramName, Exception innerException)".
