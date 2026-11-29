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


#### Package

36. **Package metadata gaps** (low, read).
    * **Why:** the nuspec's `<repository>` has a commit but no URL, there's no symbols package (so the SourceLink data goes nowhere), and there are no release notes.
    * **Fix:** add `PublishRepositoryUrl`, `IncludeSymbols` with `SymbolPackageFormat` `snupkg`, and `PackageReleaseNotes` (a link to the ChangeLog) to Directory.Build.props, and build the release package with `-p:ContinuousIntegrationBuild=true`.

#### Back burner

