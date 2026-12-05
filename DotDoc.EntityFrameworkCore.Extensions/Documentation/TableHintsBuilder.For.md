#### [DotDoc\.EntityFrameworkCore\.Extensions](Home 'Home')
### [DotDoc\.EntityFrameworkCore\.Extensions\.TableHints](DotDoc.EntityFrameworkCore.Extensions.TableHints 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints').[TableHintsBuilder](TableHintsBuilder 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder')

## TableHintsBuilder\.For Method

| Overloads | |
| :--- | :--- |
| [For\(IEntityType, IEnumerable&lt;ITableHint&gt;\)](TableHintsBuilder.For#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(Microsoft.EntityFrameworkCore.Metadata.IEntityType,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_) 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(Microsoft\.EntityFrameworkCore\.Metadata\.IEntityType, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)') | Adds table hints to the table \(or view\) of an entity type\. |
| [For\(string, IEnumerable&lt;ITableHint&gt;\)](TableHintsBuilder.For#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(string,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_) 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(string, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)') | Adds table hints to the table \(or view\) of an entity type, found by its name\. |
| [For&lt;TEntity&gt;\(IEnumerable&lt;ITableHint&gt;\)](TableHintsBuilder.For#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For_TEntity_(System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_) 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\<TEntity\>\(System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)') | Adds table hints to the table \(or view\) of an entity type\. |

<a name='DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(Microsoft.EntityFrameworkCore.Metadata.IEntityType,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_)'></a>

## TableHintsBuilder\.For\(IEntityType, IEnumerable\<ITableHint\>\) Method

Adds table hints to the table \(or view\) of an entity type\.

```csharp
public DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder For(Microsoft.EntityFrameworkCore.Metadata.IEntityType entityType, params System.Collections.Generic.IEnumerable<DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint> tableHints);
```
#### Parameters

<a name='DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(Microsoft.EntityFrameworkCore.Metadata.IEntityType,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).entityType'></a>

`entityType` [Microsoft\.EntityFrameworkCore\.Metadata\.IEntityType](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.metadata.ientitytype 'Microsoft\.EntityFrameworkCore\.Metadata\.IEntityType')

The entity type\.

<a name='DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(Microsoft.EntityFrameworkCore.Metadata.IEntityType,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).tableHints'></a>

`tableHints` [System\.Collections\.Generic\.IEnumerable&lt;](https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.ienumerable-1 'System\.Collections\.Generic\.IEnumerable\`1')[ITableHint](ITableHint 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint')[&gt;](https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.ienumerable-1 'System\.Collections\.Generic\.IEnumerable\`1')

The table hints to add\.

#### Returns
[TableHintsBuilder](TableHintsBuilder 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder')  
The same builder instance so multiple calls can be chained\.

#### Exceptions

[System\.ArgumentNullException](https://learn.microsoft.com/en-us/dotnet/api/system.argumentnullexception 'System\.ArgumentNullException')  
[entityType](TableHintsBuilder#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(Microsoft.EntityFrameworkCore.Metadata.IEntityType,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).entityType 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(Microsoft\.EntityFrameworkCore\.Metadata\.IEntityType, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)\.entityType') or [tableHints](TableHintsBuilder#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(Microsoft.EntityFrameworkCore.Metadata.IEntityType,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).tableHints 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(Microsoft\.EntityFrameworkCore\.Metadata\.IEntityType, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)\.tableHints') is [null](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/null 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/keywords/null')\.

[System\.ArgumentException](https://learn.microsoft.com/en-us/dotnet/api/system.argumentexception 'System\.ArgumentException')  
[entityType](TableHintsBuilder#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(Microsoft.EntityFrameworkCore.Metadata.IEntityType,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).entityType 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(Microsoft\.EntityFrameworkCore\.Metadata\.IEntityType, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)\.entityType') isn't an entity type in the model of the query's context, [tableHints](TableHintsBuilder#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(Microsoft.EntityFrameworkCore.Metadata.IEntityType,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).tableHints 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(Microsoft\.EntityFrameworkCore\.Metadata\.IEntityType, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)\.tableHints') is empty or contains
            a [null](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/null 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/keywords/null') hint, the entity type isn't mapped to a table or view, or its table or view has already been given hints\.

### Remarks
This overload takes the entity type itself, so it can be used for a shared type entity type\.

<a name='DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(string,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_)'></a>

## TableHintsBuilder\.For\(string, IEnumerable\<ITableHint\>\) Method

Adds table hints to the table \(or view\) of an entity type, found by its name\.

```csharp
public DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder For(string entityTypeName, params System.Collections.Generic.IEnumerable<DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint> tableHints);
```
#### Parameters

<a name='DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(string,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).entityTypeName'></a>

`entityTypeName` [System\.String](https://learn.microsoft.com/en-us/dotnet/api/system.string 'System\.String')

The name of the entity type: for a shared type entity type the name it was given in the model, otherwise the full name of its class\.

<a name='DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(string,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).tableHints'></a>

`tableHints` [System\.Collections\.Generic\.IEnumerable&lt;](https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.ienumerable-1 'System\.Collections\.Generic\.IEnumerable\`1')[ITableHint](ITableHint 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint')[&gt;](https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.ienumerable-1 'System\.Collections\.Generic\.IEnumerable\`1')

The table hints to add\.

#### Returns
[TableHintsBuilder](TableHintsBuilder 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder')  
The same builder instance so multiple calls can be chained\.

#### Exceptions

[System\.ArgumentNullException](https://learn.microsoft.com/en-us/dotnet/api/system.argumentnullexception 'System\.ArgumentNullException')  
[entityTypeName](TableHintsBuilder#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(string,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).entityTypeName 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(string, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)\.entityTypeName') or [tableHints](TableHintsBuilder#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(string,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).tableHints 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(string, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)\.tableHints') is [null](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/null 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/keywords/null')\.

[System\.ArgumentException](https://learn.microsoft.com/en-us/dotnet/api/system.argumentexception 'System\.ArgumentException')  
[entityTypeName](TableHintsBuilder#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(string,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).entityTypeName 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(string, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)\.entityTypeName') is empty or isn't the name of an entity type in the model, [tableHints](TableHintsBuilder#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For(string,System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).tableHints 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\(string, System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)\.tableHints') is empty or
            contains a [null](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/null 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/keywords/null') hint, the entity type isn't mapped to a table or view, or its table or view has already been given hints\.

### Remarks

This overload finds the entity type by its name, so it can be used for a shared type entity type, e.g. when one class is mapped to several
entity types, each with its own table.

The hints are added to every use of the table in the query, and only to that table. For an entity type in a table-per-type hierarchy that's
the entity type's own table, not the tables of its base types.

An entity type mapped to both a table and a view (ToTable and ToView) is read from the view and written to the table (e.g. by ExecuteUpdate
and ExecuteDelete), so the hints are added to both. SQL Server then rejects a hint that is only valid on one of them, e.g. NOEXPAND, which
is only valid on a view.

<a name='DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For_TEntity_(System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_)'></a>

## TableHintsBuilder\.For\<TEntity\>\(IEnumerable\<ITableHint\>\) Method

Adds table hints to the table \(or view\) of an entity type\.

```csharp
public DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder For<TEntity>(params System.Collections.Generic.IEnumerable<DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint> tableHints)
    where TEntity : class;
```
#### Type parameters

<a name='DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For_TEntity_(System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).TEntity'></a>

`TEntity`

The entity type\.
#### Parameters

<a name='DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For_TEntity_(System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).tableHints'></a>

`tableHints` [System\.Collections\.Generic\.IEnumerable&lt;](https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.ienumerable-1 'System\.Collections\.Generic\.IEnumerable\`1')[ITableHint](ITableHint 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint')[&gt;](https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.ienumerable-1 'System\.Collections\.Generic\.IEnumerable\`1')

The table hints to add\.

#### Returns
[TableHintsBuilder](TableHintsBuilder 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder')  
The same builder instance so multiple calls can be chained\.

#### Exceptions

[System\.ArgumentNullException](https://learn.microsoft.com/en-us/dotnet/api/system.argumentnullexception 'System\.ArgumentNullException')  
[tableHints](TableHintsBuilder#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For_TEntity_(System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).tableHints 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\<TEntity\>\(System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)\.tableHints') is [null](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/null 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/keywords/null')\.

[System\.ArgumentException](https://learn.microsoft.com/en-us/dotnet/api/system.argumentexception 'System\.ArgumentException')  
[tableHints](TableHintsBuilder#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For_TEntity_(System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).tableHints 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\<TEntity\>\(System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)\.tableHints') is empty or contains a [null](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/null 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/keywords/null') hint, [TEntity](TableHintsBuilder#DotDoc.EntityFrameworkCore.Extensions.TableHints.TableHintsBuilder.For_TEntity_(System.Collections.Generic.IEnumerable_DotDoc.EntityFrameworkCore.Extensions.TableHints.ITableHint_).TEntity 'DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.TableHintsBuilder\.For\<TEntity\>\(System\.Collections\.Generic\.IEnumerable\<DotDoc\.EntityFrameworkCore\.Extensions\.TableHints\.ITableHint\>\)\.TEntity') isn't an entity type in the
            model \(or is a shared type entity type\), isn't mapped to a table or view, or its table or view has already been given hints\.

### Remarks

The hints are added to every use of the table in the query, and only to that table. For an entity type in a table-per-type hierarchy that's
the entity type's own table, not the tables of its base types.

An entity type mapped to both a table and a view (ToTable and ToView) is read from the view and written to the table (e.g. by ExecuteUpdate
and ExecuteDelete), so the hints are added to both. SQL Server then rejects a hint that is only valid on one of them, e.g. NOEXPAND, which
is only valid on a view.