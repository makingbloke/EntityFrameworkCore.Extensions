// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using System.Reflection;

namespace DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction;

/// <summary>
/// FreeTextSearch Function Arguments.
/// </summary>
internal sealed class FreeTextSearchArguments
{
    #region public constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="FreeTextSearchArguments"/> class.
    /// </summary>
    /// <param name="method">The <see cref="MethodInfo"/> of the method being called.</param>
    /// <param name="arguments">Method arguments.</param>
    /// <exception cref="ArgumentNullException"><paramref name="method"/> or <paramref name="arguments"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The property reference argument is not a column, the use stemming or language term argument is not a constant, or <paramref name="method"/> has an argument that isn't recognised.</exception>
    public FreeTextSearchArguments(MethodInfo method, IReadOnlyList<SqlExpression> arguments)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(arguments);

        this.DbFunctions = null!;
        this.PropertyReference = null!;
        this.FreeText = null!;
        this.UseStemming = null;
        this.LanguageTerm = null;

        foreach ((ParameterInfo parameter, SqlExpression argument) in method.GetParameters().Zip(arguments))
        {
            switch (parameter.Name)
            {
                case "dbFunctions":
                    this.DbFunctions = argument;
                    break;

                case "propertyReference":
                    this.PropertyReference = argument is ColumnExpression propertyReference
                        ? propertyReference
                        : throw new InvalidOperationException($"The {parameter.Name} argument of FreeTextSearch must be a property mapped to a column, not an expression such as a method call or a concatenation.");
                    break;

                case "freeText":
                    this.FreeText = argument;
                    break;

                case "useStemming":
                    this.UseStemming = argument is SqlConstantExpression useStemming
                        ? useStemming
                        : throw new InvalidOperationException($"The {parameter.Name} argument of FreeTextSearch must be a constant or a variable, not a column or an expression that uses one.");
                    break;

                case "languageTerm":
                    this.LanguageTerm = argument is SqlConstantExpression languageTerm
                        ? languageTerm
                        : throw new InvalidOperationException($"The {parameter.Name} argument of FreeTextSearch must be a constant or a variable, not a column or an expression that uses one.");
                    break;

                default:
                    throw new InvalidOperationException($"Unsupported argument name: {parameter.Name}");
            }
        }
    }

    #endregion public constructors

    #region public properties

    /// <summary>
    /// Gets the DbFunctions argument.
    /// </summary>
    public SqlExpression DbFunctions { get; }

    /// <summary>
    /// Gets the property reference argument.
    /// </summary>
    public ColumnExpression PropertyReference { get; }

    /// <summary>
    /// Gets the free text argument.
    /// </summary>
    public SqlExpression FreeText { get; }

    /// <summary>
    /// Gets a value indicating whether the search will use stemming.
    /// </summary>
    public SqlConstantExpression? UseStemming { get; }

    /// <summary>
    /// Gets the language term argument.
    /// </summary>
    public SqlConstantExpression? LanguageTerm { get; }

    #endregion public properties
}
