#### [DotDoc\.EntityFrameworkCore\.Extensions](Home 'Home')
### [DotDoc\.EntityFrameworkCore\.Extensions\.TableHints](DotDoc.EntityFrameworkCore.Extensions.TableHints 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints')

## TableHintsBuilder Class

Builds the table hints for a query, for each entity type's table or view \(used by [WithTableHints&lt;TSource&gt;\(this IQueryable&lt;TSource&gt;, Action&lt;TableHintsBuilder&gt;\)](TableHintExtensions.WithTableHints.TPFZAZRXFWK2D6X2T3OZKQ1F3 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintExtensions\.WithTableHints\<TSource\>\(this System\.Linq\.IQueryable\<TSource\>, System\.Action\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\>\)')\)\.

```csharp
public sealed class TableHintsBuilder
```

Inheritance [System\.Object](https://learn.microsoft.com/en-us/dotnet/api/system.object 'System\.Object') → TableHintsBuilder

| Methods | |
| :--- | :--- |
| [For\(IEntityType, IEnumerable&lt;ITableHint&gt;\)](TableHintsBuilder.For#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(Microsoft.EntityFrameworkCore.Metadata.IEntityType,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_) 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(Microsoft\.EntityFrameworkCore\.Metadata\.IEntityType, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)') | Adds table hints to the table \(or view\) of an entity type\. |
| [For\(string, IEnumerable&lt;ITableHint&gt;\)](TableHintsBuilder.For#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(string,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_) 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(string, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)') | Adds table hints to the table \(or view\) of an entity type, found by its name\. |
| [For&lt;TEntity&gt;\(IEnumerable&lt;ITableHint&gt;\)](TableHintsBuilder.For#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For_TEntity_(System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_) 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\<TEntity\>\(System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)') | Adds table hints to the table \(or view\) of an entity type\. |
