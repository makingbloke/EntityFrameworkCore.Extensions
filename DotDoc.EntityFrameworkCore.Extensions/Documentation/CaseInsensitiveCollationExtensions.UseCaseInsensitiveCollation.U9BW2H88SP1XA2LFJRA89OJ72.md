#### [DotDoc\.EntityFrameworkCore\.Extensions](Home 'Home')
### [DotDoc\.EntityFrameworkCore\.Extensions\.CaseInsensitivity](DotDoc.EntityFrameworkCore.Extensions.CaseInsensitivity 'DotDoc\.EntityFrameworkCore\.Extensions\.CaseInsensitivity').[CaseInsensitiveCollationExtensions](CaseInsensitiveCollationExtensions 'DotDoc\.EntityFrameworkCore\.Extensions\.CaseInsensitivity\.CaseInsensitiveCollationExtensions')

## CaseInsensitiveCollationExtensions\.UseCaseInsensitiveCollation\(this ModelBuilder, string\) Method

Use Case Insensitive Collation\.

```csharp
public static Microsoft.EntityFrameworkCore.ModelBuilder UseCaseInsensitiveCollation(this Microsoft.EntityFrameworkCore.ModelBuilder modelBuilder, string? databaseType);
```
#### Parameters

<a name='DotDoc.EntityFrameworkCore.Extensions.CaseInsensitivity.CaseInsensitiveCollationExtensions.UseCaseInsensitiveCollation(thisMicrosoft.EntityFrameworkCore.ModelBuilder,string).modelBuilder'></a>

`modelBuilder` [Microsoft\.EntityFrameworkCore\.ModelBuilder](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.modelbuilder 'Microsoft\.EntityFrameworkCore\.ModelBuilder')

The builder used to construct the model for the context\.

<a name='DotDoc.EntityFrameworkCore.Extensions.CaseInsensitivity.CaseInsensitiveCollationExtensions.UseCaseInsensitiveCollation(thisMicrosoft.EntityFrameworkCore.ModelBuilder,string).databaseType'></a>

`databaseType` [System\.String](https://learn.microsoft.com/en-us/dotnet/api/system.string 'System\.String')

The database type\.

#### Returns
[Microsoft\.EntityFrameworkCore\.ModelBuilder](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.modelbuilder 'Microsoft\.EntityFrameworkCore\.ModelBuilder')  
The same builder instance so multiple calls can be chained\.

#### Exceptions

[System\.ArgumentNullException](https://learn.microsoft.com/en-us/dotnet/api/system.argumentnullexception 'System\.ArgumentNullException')  
[modelBuilder](CaseInsensitiveCollationExtensions.UseCaseInsensitiveCollation.U9BW2H88SP1XA2LFJRA89OJ72#DotDoc.EntityFrameworkCore.Extensions.CaseInsensitivity.CaseInsensitiveCollationExtensions.UseCaseInsensitiveCollation(thisMicrosoft.EntityFrameworkCore.ModelBuilder,string).modelBuilder 'DotDoc\.EntityFrameworkCore\.Extensions\.CaseInsensitivity\.CaseInsensitiveCollationExtensions\.UseCaseInsensitiveCollation\(this Microsoft\.EntityFrameworkCore\.ModelBuilder, string\)\.modelBuilder') is [null](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/null 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/keywords/null')\.

[UnsupportedDatabaseTypeException](UnsupportedDatabaseTypeException 'DotDoc\.EntityFrameworkCore\.Extensions\.DatabaseType\.UnsupportedDatabaseTypeException')  
[databaseType](CaseInsensitiveCollationExtensions.UseCaseInsensitiveCollation.U9BW2H88SP1XA2LFJRA89OJ72#DotDoc.EntityFrameworkCore.Extensions.CaseInsensitivity.CaseInsensitiveCollationExtensions.UseCaseInsensitiveCollation(thisMicrosoft.EntityFrameworkCore.ModelBuilder,string).databaseType 'DotDoc\.EntityFrameworkCore\.Extensions\.CaseInsensitivity\.CaseInsensitiveCollationExtensions\.UseCaseInsensitiveCollation\(this Microsoft\.EntityFrameworkCore\.ModelBuilder, string\)\.databaseType') is not SQLite or SQL Server\.

### Remarks

On SQL Server it sets the database collation to Latin1_General_100_CI_AS_SC_UTF8 (case insensitive, accent sensitive), which every column
without its own collation uses. SQLite has no database collation, so it sets the NOCASE collation on every property stored as text (a string
or char, or a value stored as one through a value converter) that doesn't already have a collation. It only sees the model as it is when
it's called, so an entity type added, or a value converter set, after it is called doesn't get NOCASE (a value converter set in
ConfigureConventions is always seen, as it's applied before OnModelCreating).

Comparing two columns with different collations (for example a property given its own collation with UseCollation, or an entity type added
to the model after this is called) behaves differently on the two databases:
- SQLite uses the collation of the left-hand column, and a column without a collation is BINARY. So when only one column is NOCASE,
  `a.Name == b.Code` and `b.Code == a.Name` can give different results, and a join's results depend on which side each key is on.
  With UseSqliteNoCaseReplacement, string methods follow the same rule, with the column they're called on as the left-hand column, so
  `a.Name.Contains(b.Code)` ignores case when a.Name is NOCASE, whatever the collation of b.Code, and `b.Code.Contains(a.Name)`
  doesn't when b.Code has no collation.
- SQL Server throws an exception ("Cannot resolve the collation conflict"), for the comparison and for the string methods.

To get the same result on both, give one side an explicit collation with `EF.Functions.Collate` (NOCASE on SQLite,
Latin1_General_100_CI_AS_SC_UTF8 on SQL Server), which takes precedence on both databases, e.g. `EF.Functions.Collate(a.Name, "NOCASE") == b.Code`.
Comparing a column with a parameter or a constant always uses the column's collation.

On SQLite, only a column or an explicit collation has a collation: the result of a function (Trim, Replace, Substring, ToLower...), a
concatenation, a `??` or conditional expression, or a subquery has none, even when its operands are NOCASE, so comparing it is case
sensitive, while SQL Server gives it the column's collation. To get the same result on both, give it an explicit collation with
`EF.Functions.Collate`, e.g. `EF.Functions.Collate(a.Name.Trim(), "NOCASE") == "abc"` on SQLite.