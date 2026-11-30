# EntityFrameworkCore.Extensions

Copyright ©2021-2026 Mike King.  
Licensed using the MIT licence. See the [License.txt](https://github.com/makingbloke/EntityFrameworkCore.Extensions/blob/master/License.txt) file for more information.  

UUIDNext by Matthieu Mourisson.  
Licensed using the BSD Zero Clause.  

https://github.com/mareek/UUIDNext  

## Overview

EntityFrameworkCore.Extensions is a set of utility extension methods for Entity Framework Core.

The API documentation, generated from the code comments, is in the [wiki](https://github.com/makingbloke/EntityFrameworkCore.Extensions/wiki).

## Pre-Requisites

The library and tests use .NET 11 and Entity Framework Core v11.

## Upgrading to 7.0.0.0

Version 7.0.0.0 has breaking changes. These are the ones most likely to affect existing code; see the [ChangeLog](https://github.com/makingbloke/EntityFrameworkCore.Extensions/blob/master/ChangeLog.md) for the full list.

* `WithTableHints` now takes a builder that names the entity type each set of hints is for. Replace `WithTableHints(hints)` with `WithTableHints(h => h.For<TEntity>(hints))`. A hint that should also apply to joined, included or subquery tables (such as `NoLock`) must now be given for each of their entity types too.
* On SQL Server, `WithTableHints` now throws an `InvalidOperationException` if `UseTableHintExtensions()` hasn't been called. Previously the hints were silently ignored.
* `ExecuteDeleteGetRowsAsync`, `ExecuteInsertAsync`, `ExecuteInsertGetRowAsync`, `ExecuteUpdateGetRowsAsync` and the `ExecuteUpsert` methods now throw an `InvalidOperationException` if `UseExecuteUpdateExtensions()` hasn't been called when configuring the context.
* `SqlServerTableHints.Updlock` is renamed `UpdLock`, and `SqlServerTableHints.SpacialWindowMaxCells` is renamed `SpatialWindowMaxCells`.
* `UtilityExtensions` is split into `GuidExtensions`, `DatabaseExistsExtensions`, `GetDbContextExtensions`, `DelimitedIdentifierExtensions` and `CaseInsensitiveCollationExtensions`. Calls made as extension methods still work (apart from the namespace change below), but calls through the `UtilityExtensions` class name need updating, and existing code must be recompiled.
* `UseCaseInsensitiveCollation` has moved to the `DotDoc.EntityFrameworkCore.Extensions.CaseInsensitivity` namespace. Add `using DotDoc.EntityFrameworkCore.Extensions.CaseInsensitivity;` where it is called.
* On SQL Server, `UseCaseInsensitiveCollation` now sets the database collation to `Latin1_General_100_CI_AS_SC_UTF8` instead of `SQL_Latin1_General_CP1_CI_AS`, which needs SQL Server 2019 or later. Existing columns keep the old collation, and comparing or joining them with new columns throws a collation conflict error, so regenerate existing databases or change the collation of each string column.
* The SQLite NoCase replacement (`UseSqliteNoCaseReplacement`) is now accent sensitive, to match SQL Server. Run `REINDEX NOCASE` once on existing SQLite databases with indexes on NOCASE columns, on a connection that uses `UseSqliteNoCaseReplacement()` (e.g. `context.Database.ExecuteSqlRawAsync("REINDEX NOCASE")`).

## Limitations

* SQLite and SQL Server are the only databases currently supported.
* With `UseSqliteNoCaseReplacement()`, SQLite's `NOCASE` collation treats `ß` as `ss`, `æ` as `ae` and `œ` as `oe` when comparing, sorting and grouping (including which values a unique index treats as duplicates), as SQL Server's `Latin1_General_100_CI_AS_SC_UTF8` collation (set by `UseCaseInsensitiveCollation()`) does, so `'straße' = 'STRASSE'` is true on both. The string methods on a `NOCASE` column (`Contains`, `IndexOf`, `StartsWith`, `EndsWith`, `Replace`, the `Trim` methods and `EF.Functions.Like`) still treat them as different letters on SQLite, so `Contains("SS")` doesn't find `Straße` on SQLite, but does on SQL Server.

## FreeTextSearch Extensions Example

This provides methods for database independent free text searching (meaning the same LINQ statements can be used to query free text tables in either SQL Server or SQLite).  

### Pre-Requisites

* Call `UseFreeTextSearchExtensions()` when configuring the context (e.g. `optionsBuilder.UseFreeTextSearchExtensions()` in `OnConfiguring`).  

* Free text tables can be configured in the context as ordinary entity types or as shared type entities. In SQLite, shared type entities are only needed to have the stemming table in the model with the same class as the table being searched (as in the example below).  

* In SQL Server a full text catalogue must be created and a full text index created for each field to be searched.  

* In SQLite the table being searched must be an FTS table (contentless or external content tables are supported). If stemming (searching by the root of an English word, e.g. searching for swim will find swims and swimming; the porter tokeniser only strips suffixes, so it won't find swam or swum) is required then an identical table must be configured (using the porter tokeniser) and populated with the same data.  

* In SQLite the non-stemming table must be associated with the stemming table using the SetStemmingTable annotation (see example below). The stemming table must have the same column names as the non-stemming table. It doesn't need to be in the model, unless you want to read or write it with EF Core (the example below configures it so that rows can be added to it).  

**from OnModelCreating in Context.cs**  

```
// Set up the model for the FreeText and FreeText_Stemming tables.
modelBuilder.SharedTypeEntity<FreeText>(TestFreeTextTableName);

// In SQLite associate the stemming table with the non-stemming table
// and the Id column with the value of the ROWID column.
if (this.DatabaseType == DatabaseTypes.Sqlite)
{
    modelBuilder.SharedTypeEntity<FreeText>(TestFreeTextTableName)
        .SetStemmingTable(TestFreeTextStemmingTableName)
        .Property<long>(nameof(FreeText.Id))
        .HasColumnName("ROWID");

    modelBuilder.SharedTypeEntity<FreeText>(TestFreeTextStemmingTableName)
        .Property<long>(nameof(FreeText.Id))
        .HasColumnName("ROWID");
}
```

(For an example of creating a full text catalogue and index in SQL Server, see `HasFullTextCatalog` and `HasFullTextIndex` in `OnModelCreating` in [Context.cs](https://github.com/makingbloke/EntityFrameworkCore.Extensions/blob/master/DotDoc.EntityFrameworkCore.Extensions.Tests/Data/Context.cs). For an example of creating the FTS tables in SQLite, see the `SqliteInitialiseFreeTextAsync` method in [DatabaseUtils.cs](https://github.com/makingbloke/EntityFrameworkCore.Extensions/blob/master/DotDoc.EntityFrameworkCore.Extensions.Tests/Data/DatabaseUtils.cs).)  

**Using the FreeTextSearch methods**  

```
List<FreeText> rows = await context.TestFreeText
    .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "apple", true))
    .ToListAsync()
    .ConfigureAwait(false);
```

This searches the field FreeTextField in the table TestFreeText for the word "apple" using stemming.  

Behind the scenes:

* In SQL Server the query being generated is modified to use the correct free text function (either FreeText or Contains) depending on whether stemming is required.  

* In SQLite a table searched with stemming is replaced with its stemming table in the SQL being generated. Each use of a table in a query is replaced (or not) separately, so for example each side of a self join, a subquery and each part of a union can use stemming or not.  

LanguageTerm is a value used by SQL Server to specify the language for the search. The default is the database language (see the SQL Server documentation for details). This value is ignored when using SQLite.  

**Important**  

* In SQLite, when the same table is searched more than once (e.g. two calls to `FreeTextSearch` on the same entity in a `Where`), the value of useStemming is determined by the first call, and the value on any subsequent calls is ignored. To search the same table with and without stemming, use the table twice in the query, matching the rows by a value that is the same in both tables (such as a property mapped to ROWID, as in the example above):  

  ```
  List<FreeText> rows = await context.TestFreeText
      .Where(e => EF.Functions.FreeTextSearch(e.FreeTextField!, "pie", false)
          && context.TestFreeText.Any(s => s.Id == e.Id && EF.Functions.FreeTextSearch(s.FreeTextField!, "apples", true)))
      .ToListAsync()
      .ConfigureAwait(false);
  ```

  This is not a limitation with SQL Server.  

* In SQLite the FreeTextSearch extensions use the library's own query generator (as the ExecuteUpdate extensions do, and on SQL Server the table hints), so they can't be used alongside another extension library that replaces EF Core's query generator.  

## IsUniqueConstraintException Example

**Note:** In version 7.0.0.0 `IsUniqueConstraintException` has replaced `UseUniqueConstraintInterceptor()` (the unique constraint interceptor), `UniqueConstraintException`, `UniqueConstraintDetails` and `GetUniqueConstraintDetailsAsync`, which have been removed. The table and field names they returned were not reliable, so callers that used them should catch the `DbUpdateException` and use `IsUniqueConstraintException` instead.  

`IsUniqueConstraintException` is an extension method on `Exception` in the `DotDoc.EntityFrameworkCore.Extensions.Utilities` namespace. This provides a database independent way to check if an exception was caused by a unique constraint violation (a unique index, a unique constraint or a primary key). The same code works with SQL Server and SQLite. It checks the database error code rather than the error message, so it works whatever language the database uses, and with exceptions from `SaveChanges` and from other methods such as `ExecuteUpdate` or raw SQL.  

**Using IsUniqueConstraintException**  

```
try
{
    context.Customers.Add(customer);
    await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
}
catch (DbUpdateException ex) when (ex.IsUniqueConstraintException())
{
    // A row with the same unique value already exists.
}
```

**Finding which value clashed**  

If a table has more than one unique constraint (for example, unique `Email` and `UserName` fields), the exception doesn't say which one failed.  

Don't rely on checking for an existing value before saving: another user can insert the same value between the check and the save. Instead, check after the exception has been caught. The database has already rejected the row, so a duplicate can't get in. If the clashing row is deleted between the exception and the check, the worst that happens is a less specific message.  

```
catch (DbUpdateException ex) when (ex.IsUniqueConstraintException())
{
    if (await context.Customers.AnyAsync(c => c.Email == customer.Email, cancellationToken).ConfigureAwait(false))
    {
        message = "That email address is already registered.";
    }
    else if (await context.Customers.AnyAsync(c => c.UserName == customer.UserName, cancellationToken).ConfigureAwait(false))
    {
        message = "That user name is taken.";
    }
    else
    {
        message = "A matching customer already exists.";
    }
}
```

If you started a transaction yourself, roll it back before running these queries (on SQL Server a unique constraint error can leave the transaction unusable, e.g. when `XACT_ABORT` is on). `SaveChanges` rolls back its own transaction when it fails.  

## SQLite NoCase Replacement

`UseSqliteNoCaseReplacement()` replaces SQLite's `NOCASE` collation and its `lower` and `upper` functions with Unicode versions (SQLite's own only handle ASCII letters). They are case insensitive but accent sensitive, matching the SQL Server `Latin1_General_100_CI_AS_SC_UTF8` collation set by `UseCaseInsensitiveCollation()`.

### Connection Pooling

Microsoft.Data.Sqlite pools connections by default, with one pool per connection string. Once any connection using a connection string has called `UseSqliteNoCaseReplacement()`, **every** later connection with that connection string must call it too: every `DbContext`, any `SqliteConnection` opened directly, and design-time tools such as `dotnet ef`.

When a connection goes back to the pool, Microsoft.Data.Sqlite removes the collation and functions registered on it, and SQLite can't fall back to its built-in `NOCASE`, `lower` and `upper` on that connection. A later connection that doesn't register them again fails with:

* `SQLite Error 1: 'no such collation sequence: NOCASE'`
* `SQLite Error 1: 'wrong number of arguments to function upper()'` (or `lower()`)

To use connections with and without the replacement on the same database, give them different connection strings, or turn pooling off (`Pooling=False`) for one set of them.
