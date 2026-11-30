#### [DotDoc\.EntityFrameworkCore\.Extensions](Home 'Home')
### [DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction](DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction').[FreeTextSearchDbFunctionsExtensions](FreeTextSearchDbFunctionsExtensions 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions')

## FreeTextSearchDbFunctionsExtensions\.FreeTextSearch Method

| Overloads | |
| :--- | :--- |
| [FreeTextSearch\(this DbFunctions, object, string\)](FreeTextSearchDbFunctionsExtensions.FreeTextSearch#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string) 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string\)') | Perform a free text search\. |
| [FreeTextSearch\(this DbFunctions, object, string, bool\)](FreeTextSearchDbFunctionsExtensions.FreeTextSearch#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool) 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, bool\)') | Perform a free text search\. |
| [FreeTextSearch\(this DbFunctions, object, string, bool, int\)](FreeTextSearchDbFunctionsExtensions.FreeTextSearch#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int) 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, bool, int\)') | Perform a free text search\. |
| [FreeTextSearch\(this DbFunctions, object, string, int\)](FreeTextSearchDbFunctionsExtensions.FreeTextSearch#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,int) 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, int\)') | Perform a free text search\. |

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string)'></a>

## FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this DbFunctions, object, string\) Method

Perform a free text search\.

```csharp
public static bool FreeTextSearch(this Microsoft.EntityFrameworkCore.DbFunctions dbFunctions, object propertyReference, string freeText);
```
#### Parameters

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string).dbFunctions'></a>

`dbFunctions` [Microsoft\.EntityFrameworkCore\.DbFunctions](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.dbfunctions 'Microsoft\.EntityFrameworkCore\.DbFunctions')

The [Microsoft\.EntityFrameworkCore\.DbFunctions](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.dbfunctions 'Microsoft\.EntityFrameworkCore\.DbFunctions') instance\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string).propertyReference'></a>

`propertyReference` [System\.Object](https://learn.microsoft.com/en-us/dotnet/api/system.object 'System\.Object')

The property on which the search will be performed\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string).freeText'></a>

`freeText` [System\.String](https://learn.microsoft.com/en-us/dotnet/api/system.string 'System\.String')

The text that will be searched for in the property\.

#### Returns
[System\.Boolean](https://learn.microsoft.com/en-us/dotnet/api/system.boolean 'System\.Boolean')  
A [System\.Boolean](https://learn.microsoft.com/en-us/dotnet/api/system.boolean 'System\.Boolean') value indicating whether the text exists in the property\.

#### Exceptions

[System\.InvalidOperationException](https://learn.microsoft.com/en-us/dotnet/api/system.invalidoperationexception 'System\.InvalidOperationException')  
The method is called directly, rather than translated to SQL as part of an EF Core query \(e\.g\. because the query has switched to client
evaluation\), or, when the query is translated, [propertyReference](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string).propertyReference 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string\)\.propertyReference') isn't a property mapped to a column\.

### Remarks
[freeText](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string).freeText 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string\)\.freeText') is passed to the database's own full\-text search, so it must follow that database's syntax, and the same
            text can give different results on each database\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool)'></a>

## FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this DbFunctions, object, string, bool\) Method

Perform a free text search\.

```csharp
public static bool FreeTextSearch(this Microsoft.EntityFrameworkCore.DbFunctions dbFunctions, object propertyReference, string freeText, bool useStemming);
```
#### Parameters

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool).dbFunctions'></a>

`dbFunctions` [Microsoft\.EntityFrameworkCore\.DbFunctions](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.dbfunctions 'Microsoft\.EntityFrameworkCore\.DbFunctions')

The [Microsoft\.EntityFrameworkCore\.DbFunctions](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.dbfunctions 'Microsoft\.EntityFrameworkCore\.DbFunctions') instance\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool).propertyReference'></a>

`propertyReference` [System\.Object](https://learn.microsoft.com/en-us/dotnet/api/system.object 'System\.Object')

The property on which the search will be performed\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool).freeText'></a>

`freeText` [System\.String](https://learn.microsoft.com/en-us/dotnet/api/system.string 'System\.String')

The text that will be searched for in the property\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool).useStemming'></a>

`useStemming` [System\.Boolean](https://learn.microsoft.com/en-us/dotnet/api/system.boolean 'System\.Boolean')

A value indicating whether stemming will be used when searching\. It must be a constant or a variable, not a column or an expression that uses one\.

#### Returns
[System\.Boolean](https://learn.microsoft.com/en-us/dotnet/api/system.boolean 'System\.Boolean')  
A [System\.Boolean](https://learn.microsoft.com/en-us/dotnet/api/system.boolean 'System\.Boolean') value indicating whether the text exists in the property\.

#### Exceptions

[System\.InvalidOperationException](https://learn.microsoft.com/en-us/dotnet/api/system.invalidoperationexception 'System\.InvalidOperationException')  
The method is called directly, rather than translated to SQL as part of an EF Core query \(e\.g\. because the query has switched to client
evaluation\), or, when the query is translated, [propertyReference](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool).propertyReference 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, bool\)\.propertyReference') isn't a property mapped to a column,
[useStemming](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool).useStemming 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, bool\)\.useStemming') isn't a constant or a variable, or \(SQLite\) [useStemming](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool).useStemming 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, bool\)\.useStemming') is [true](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/bool 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/builtin\-types/bool') and
the column's table has no stemming table set \(`SetStemmingTable`\), or more than one\.

### Remarks
[freeText](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool).freeText 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, bool\)\.freeText') is passed to the database's own full\-text search, so it must follow that database's syntax, and the same
            text can give different results on each database\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int)'></a>

## FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this DbFunctions, object, string, bool, int\) Method

Perform a free text search\.

```csharp
public static bool FreeTextSearch(this Microsoft.EntityFrameworkCore.DbFunctions dbFunctions, object propertyReference, string freeText, bool useStemming, int languageTerm);
```
#### Parameters

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int).dbFunctions'></a>

`dbFunctions` [Microsoft\.EntityFrameworkCore\.DbFunctions](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.dbfunctions 'Microsoft\.EntityFrameworkCore\.DbFunctions')

The [Microsoft\.EntityFrameworkCore\.DbFunctions](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.dbfunctions 'Microsoft\.EntityFrameworkCore\.DbFunctions') instance\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int).propertyReference'></a>

`propertyReference` [System\.Object](https://learn.microsoft.com/en-us/dotnet/api/system.object 'System\.Object')

The property on which the search will be performed\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int).freeText'></a>

`freeText` [System\.String](https://learn.microsoft.com/en-us/dotnet/api/system.string 'System\.String')

The text that will be searched for in the property\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int).useStemming'></a>

`useStemming` [System\.Boolean](https://learn.microsoft.com/en-us/dotnet/api/system.boolean 'System\.Boolean')

A value indicating whether stemming will be used when searching\. It must be a constant or a variable, not a column or an expression that uses one\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int).languageTerm'></a>

`languageTerm` [System\.Int32](https://learn.microsoft.com/en-us/dotnet/api/system.int32 'System\.Int32')

A Language ID from the sys\.syslanguages table \(SQL Server only\)\. It must be a constant or a variable, not a column or an expression that uses one\.

#### Returns
[System\.Boolean](https://learn.microsoft.com/en-us/dotnet/api/system.boolean 'System\.Boolean')  
A [System\.Boolean](https://learn.microsoft.com/en-us/dotnet/api/system.boolean 'System\.Boolean') value indicating whether the text exists in the property\.

#### Exceptions

[System\.InvalidOperationException](https://learn.microsoft.com/en-us/dotnet/api/system.invalidoperationexception 'System\.InvalidOperationException')  
The method is called directly, rather than translated to SQL as part of an EF Core query \(e\.g\. because the query has switched to client
evaluation\), or, when the query is translated, [propertyReference](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int).propertyReference 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, bool, int\)\.propertyReference') isn't a property mapped to a column,
[useStemming](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int).useStemming 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, bool, int\)\.useStemming') or [languageTerm](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int).languageTerm 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, bool, int\)\.languageTerm') isn't a constant or a variable, or \(SQLite\) [useStemming](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int).useStemming 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, bool, int\)\.useStemming')
is [true](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/bool 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/builtin\-types/bool') and the column's table has no stemming table set \(`SetStemmingTable`\), or more than one\.

### Remarks
[freeText](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,bool,int).freeText 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, bool, int\)\.freeText') is passed to the database's own full\-text search, so it must follow that database's syntax, and the same
            text can give different results on each database\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,int)'></a>

## FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this DbFunctions, object, string, int\) Method

Perform a free text search\.

```csharp
public static bool FreeTextSearch(this Microsoft.EntityFrameworkCore.DbFunctions dbFunctions, object propertyReference, string freeText, int languageTerm);
```
#### Parameters

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,int).dbFunctions'></a>

`dbFunctions` [Microsoft\.EntityFrameworkCore\.DbFunctions](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.dbfunctions 'Microsoft\.EntityFrameworkCore\.DbFunctions')

The [Microsoft\.EntityFrameworkCore\.DbFunctions](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.dbfunctions 'Microsoft\.EntityFrameworkCore\.DbFunctions') instance\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,int).propertyReference'></a>

`propertyReference` [System\.Object](https://learn.microsoft.com/en-us/dotnet/api/system.object 'System\.Object')

The property on which the search will be performed\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,int).freeText'></a>

`freeText` [System\.String](https://learn.microsoft.com/en-us/dotnet/api/system.string 'System\.String')

The text that will be searched for in the property\.

<a name='DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,int).languageTerm'></a>

`languageTerm` [System\.Int32](https://learn.microsoft.com/en-us/dotnet/api/system.int32 'System\.Int32')

A Language ID from the sys\.syslanguages table \(SQL Server only\)\. It must be a constant or a variable, not a column or an expression that uses one\.

#### Returns
[System\.Boolean](https://learn.microsoft.com/en-us/dotnet/api/system.boolean 'System\.Boolean')  
A [System\.Boolean](https://learn.microsoft.com/en-us/dotnet/api/system.boolean 'System\.Boolean') value indicating whether the text exists in the property\.

#### Exceptions

[System\.InvalidOperationException](https://learn.microsoft.com/en-us/dotnet/api/system.invalidoperationexception 'System\.InvalidOperationException')  
The method is called directly, rather than translated to SQL as part of an EF Core query \(e\.g\. because the query has switched to client
evaluation\), or, when the query is translated, [propertyReference](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,int).propertyReference 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, int\)\.propertyReference') isn't a property mapped to a column, or
[languageTerm](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,int).languageTerm 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, int\)\.languageTerm') isn't a constant or a variable\.

### Remarks
[freeText](FreeTextSearchDbFunctionsExtensions#DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction.FreeTextSearchDbFunctionsExtensions.FreeTextSearch(thisMicrosoft.EntityFrameworkCore.DbFunctions,object,string,int).freeText 'DotDoc\.EntityFrameworkCore\.Extensions\.FreeTextSearchFunction\.FreeTextSearchDbFunctionsExtensions\.FreeTextSearch\(this Microsoft\.EntityFrameworkCore\.DbFunctions, object, string, int\)\.freeText') is passed to the database's own full\-text search, so it must follow that database's syntax, and the same
            text can give different results on each database\.