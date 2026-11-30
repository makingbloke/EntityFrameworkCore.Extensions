#### [DotDoc\.EntityFrameworkCore\.Extensions](Home 'Home')
### [DotDoc\.EntityFrameworkCore\.Extensions\.Utilities](DotDoc.EntityFrameworkCore.Extensions.Utilities 'DotDoc\.EntityFrameworkCore\.Extensions\.Utilities').[UniqueConstraintExtensions](UniqueConstraintExtensions 'DotDoc\.EntityFrameworkCore\.Extensions\.Utilities\.UniqueConstraintExtensions')

## UniqueConstraintExtensions\.IsUniqueConstraintException\(this Exception\) Method

Checks if an exception has been raised as a result of a unique constraint violation\.

```csharp
public static bool IsUniqueConstraintException(this System.Exception ex);
```
#### Parameters

<a name='DotDoc.EntityFrameworkCore.Extensions.Utilities.UniqueConstraintExtensions.IsUniqueConstraintException(thisSystem.Exception).ex'></a>

`ex` [System\.Exception](https://learn.microsoft.com/en-us/dotnet/api/system.exception 'System\.Exception')

The exception to check\.

#### Returns
[System\.Boolean](https://learn.microsoft.com/en-us/dotnet/api/system.boolean 'System\.Boolean')  
[true](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/bool 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/builtin\-types/bool') if the exception is, or contains, a unique constraint violation; otherwise, [false](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/bool 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/builtin\-types/bool')\.

#### Exceptions

[System\.ArgumentNullException](https://learn.microsoft.com/en-us/dotnet/api/system.argumentnullexception 'System\.ArgumentNullException')  
[ex](UniqueConstraintExtensions.IsUniqueConstraintException.0Y054EFF11HG5OXJEYWAYQV74#DotDoc.EntityFrameworkCore.Extensions.Utilities.UniqueConstraintExtensions.IsUniqueConstraintException(thisSystem.Exception).ex 'DotDoc\.EntityFrameworkCore\.Extensions\.Utilities\.UniqueConstraintExtensions\.IsUniqueConstraintException\(this System\.Exception\)\.ex') is [null](https://docs.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/null 'https://docs\.microsoft\.com/en\-us/dotnet/csharp/language\-reference/keywords/null')\.