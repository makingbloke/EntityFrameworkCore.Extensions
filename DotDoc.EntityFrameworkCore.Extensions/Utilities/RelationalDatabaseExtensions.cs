// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace DotDoc.EntityFrameworkCore.Extensions.Utilities;

/// <summary>
/// Relational Database Extensions.
/// </summary>
internal static class RelationalDatabaseExtensions
{
    #region internal methods

    /// <summary>
    /// Throws an exception if the database is not relational.
    /// </summary>
    /// <param name="database">The <see cref="DatabaseFacade"/>.</param>
    /// <exception cref="InvalidOperationException">The database provider is not relational.</exception>
    internal static void ThrowIfNonRelationalDatabase(this DatabaseFacade database)
    {
        if (!database.IsRelational())
        {
            throw new InvalidOperationException($"The method is only supported on relational databases ('{database.ProviderName}' is not a relational provider).");
        }
    }

    #endregion internal methods
}
