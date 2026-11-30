// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.ExecuteUpdate;

/// <summary>
/// Transaction Counting Interceptor.
/// Counts the transactions begun on a connection, so a test can check that a method failed before it began one.
/// </summary>
internal sealed class TransactionCountingInterceptor : DbTransactionInterceptor
{
    #region public properties

    /// <summary>
    /// Gets or sets the number of transactions begun.
    /// </summary>
    public int TransactionsStarted { get; set; }

    #endregion public properties

    #region public methods

    /// <inheritdoc/>
    public override DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
    {
        this.TransactionsStarted++;
        return base.TransactionStarted(connection, eventData, result);
    }

    /// <inheritdoc/>
    public override ValueTask<DbTransaction> TransactionStartedAsync(DbConnection connection, TransactionEndEventData eventData, DbTransaction result, CancellationToken cancellationToken = default)
    {
        this.TransactionsStarted++;
        return base.TransactionStartedAsync(connection, eventData, result, cancellationToken);
    }

    #endregion public methods
}
