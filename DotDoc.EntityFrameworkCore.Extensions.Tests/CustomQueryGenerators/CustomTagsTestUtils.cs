// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.CustomQueryGenerators;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.CustomQueryGenerators;

/// <summary>
/// Shared helpers for the tests that check the custom tags in the SQL.
/// </summary>
internal static class CustomTagsTestUtils
{
    #region internal methods

    /// <summary>
    /// Read the custom tags from the comment lines of some SQL, in the same way the custom query generators read a query's tags.
    /// </summary>
    /// <param name="sql">The SQL (or a logged command containing it).</param>
    /// <returns>The custom values found in the SQL's comment lines.</returns>
    internal static CustomTags GetCustomTags(string sql)
    {
        HashSet<string> comments = sql
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.StartsWith("-- ", StringComparison.Ordinal))
            .Select(line => line[3..])
            .ToHashSet();

        return CustomTagExtensions.GetCustomTags(comments);
    }

    #endregion internal methods
}
