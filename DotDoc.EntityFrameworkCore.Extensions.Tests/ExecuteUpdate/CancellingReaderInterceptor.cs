// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.ExecuteUpdate;

/// <summary>
/// Cancelling Reader Interceptor.
/// Cancels a <see cref="CancellationTokenSource"/> just after the next reader command has run, before its rows are read, so a test can
/// check what a cancellation at that point leaves behind.
/// </summary>
internal sealed class CancellingReaderInterceptor : DbCommandInterceptor
{
    #region private fields

    /// <summary>
    /// The cancellation token source to cancel after the next reader command, or <see langword="null"/> if there's none.
    /// </summary>
    private CancellationTokenSource? _cancellationTokenSource;

    #endregion private fields

    #region public properties

    /// <summary>
    /// Gets a value indicating whether the cancellation token source has been cancelled.
    /// </summary>
    public bool HasCancelled { get; private set; }

    #endregion public properties

    #region public methods

    /// <summary>
    /// Cancel a cancellation token source just after the next reader command has run.
    /// </summary>
    /// <param name="cancellationTokenSource">The cancellation token source to cancel.</param>
    public void CancelAfterNextReader(CancellationTokenSource cancellationTokenSource)
    {
        this._cancellationTokenSource = cancellationTokenSource;
    }

    /// <inheritdoc/>
    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        this.CancelIfRequested();
        return base.ReaderExecuted(command, eventData, result);
    }

    /// <inheritdoc/>
    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        this.CancelIfRequested();
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    #endregion public methods

    #region private methods

    /// <summary>
    /// Cancel the cancellation token source, if there is one, and forget it.
    /// </summary>
    private void CancelIfRequested()
    {
        CancellationTokenSource? cancellationTokenSource = Interlocked.Exchange(ref this._cancellationTokenSource, null);

        if (cancellationTokenSource is not null)
        {
            cancellationTokenSource.Cancel();
            this.HasCancelled = true;
        }
    }

    #endregion private methods
}
