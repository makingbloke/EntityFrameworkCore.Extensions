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


#### Tests

30. **SQL Server test isolation** (medium-low, read).
    * **Why:** the database name is fixed (`DatabaseUtils.TestDatabaseName`), so two runs against one server (command line and Visual Studio, two branches, CI) drop each other's database. The `createNew: false` SQL Server rows (`ExecuteScalarAsync_DateTimeOffset` / `TimeSpan` / `DateOnly` / `TimeOnly` / `Enum` / `ResultWithDefaultTypeMapping` / `NullAsNullableGuid`) fail when run on their own against a server without the database.
    * **Fix:** a database name per run, and don't rely on `createNew: false` on SQL Server.

#### Package

36. **Package metadata gaps** (low, read).
    * **Why:** the nuspec's `<repository>` has a commit but no URL, there's no symbols package (so the SourceLink data goes nowhere), and there are no release notes.
    * **Fix:** add `PublishRepositoryUrl`, `IncludeSymbols` with `SymbolPackageFormat` `snupkg`, and `PackageReleaseNotes` (a link to the ChangeLog) to Directory.Build.props, and build the release package with `-p:ContinuousIntegrationBuild=true`.

#### Back burner

7. **The NOCASE string methods don't match SQL Server for ß, æ and œ** (medium; reproduced on both).
   * **Why:** the `NOCASE` collation now expands `ß`, `æ` / `Æ` and `œ` / `Œ` to `ss`, `ae` and `oe` before comparing (`SqliteUnicodeMethods.ExpandCharacters`), as SQL Server's `Latin1_General_100_CI_AS_SC_UTF8` does, but the `nocase_*` functions still use .NET's ICU search, which treats them as single letters. So `nocase_instr('Straße x', 'SS')` is 0 on SQLite, where SQL Server's `CHARINDEX` gives 5, and `'Straße' LIKE '%SS%'` matches on SQL Server but not with `nocase_like`. Documented under Limitations in the ReadMe. SQL Server doesn't expand the capital sharp s (U+1E9E).
   * **Fix:** expand the characters in the `nocase_*` functions too. Expanding changes string lengths, so positions (`nocase_instr`, and the matches `nocase_replace` and the trims remove) must be mapped back to the original string. First find out on SQL Server what it does with a search that matches half an expansion (e.g. `'as'` in `'straße'`), `Replace` / `Trim` of part of a `ß`, and whether `LIKE`'s `_` matches `ß` as one character or two. `nocase_like` has its own matcher, so it's the biggest piece. Also check SQL Server for other expansions (e.g. `ĳ`, `ﬁ`, `ﬂ`).
