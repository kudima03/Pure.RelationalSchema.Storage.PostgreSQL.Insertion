using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Text;
using Pure.Primitives.Abstractions.String;
using Pure.Primitives.String.Operations;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.HashCodes;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Insertion;

/// <summary>
/// The wrapped table dataset with the rows inserted into its table.
/// The <c>INSERT</c> runs at most once per instance, when the first member is read:
/// synchronously for the synchronous members; on the first
/// <see cref="IAsyncEnumerator{T}.MoveNextAsync"/> of
/// <see cref="GetAsyncEnumerator"/> with
/// <see cref="DbCommand.ExecuteNonQueryAsync(CancellationToken)"/> and its token when
/// the connection is a <see cref="DbConnection"/>, synchronously otherwise.
/// A run that fails or is cancelled is not recorded, so the next read runs it again.
/// <c>Equals</c>, <c>GetHashCode</c> and <c>ToString</c> throw
/// <see cref="NotSupportedException"/> and never run it.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "The semaphore's wait handle is never created, so it holds "
        + "nothing that needs disposing."
)]
internal sealed record PostgreSqlStoredTableDataSetWithInsertedRows : IStoredTableDataSet
{
    private readonly IStoredTableDataSet _dataSet;

    private readonly IDbConnection _connection;

    private readonly IString _schemaName;

    private readonly IEnumerable<IRow> _rows;

    private readonly SemaphoreSlim _insertion = new SemaphoreSlim(1, 1);

    private bool _inserted;

    public PostgreSqlStoredTableDataSetWithInsertedRows(
        IStoredTableDataSet dataSet,
        IDbConnection connection,
        IString schemaName,
        IEnumerable<IRow> rows
    )
    {
        _dataSet = dataSet;
        _connection = connection;
        _schemaName = schemaName;
        _rows = rows;
    }

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public ITable TableSchema => Inserted().TableSchema;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Type ElementType => Inserted().ElementType;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public Expression Expression => Inserted().Expression;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    public IQueryProvider Provider => Inserted().Provider;

    public IEnumerator<IRow> GetEnumerator()
    {
        return Inserted().GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public async IAsyncEnumerator<IRow> GetAsyncEnumerator(
        CancellationToken cancellationToken = default
    )
    {
        await InsertAsync(cancellationToken);
        await using IAsyncEnumerator<IRow> rows = _dataSet.GetAsyncEnumerator(
            cancellationToken
        );
        while (await rows.MoveNextAsync())
        {
            yield return rows.Current;
        }
    }

    public bool Equals(PostgreSqlStoredTableDataSetWithInsertedRows? other)
    {
        throw new NotSupportedException();
    }

    public override int GetHashCode()
    {
        throw new NotSupportedException();
    }

    public override string ToString()
    {
        throw new NotSupportedException();
    }

    [SuppressMessage(
        "CodeQuality",
        "IDE0051",
        Justification = "Replaces the generated PrintMembers, which reads the properties"
            + " and so would run the INSERT."
    )]
    private bool PrintMembers(StringBuilder builder)
    {
        throw new NotSupportedException();
    }

    internal IStoredTableDataSet Inserted()
    {
        _insertion.Wait();
        try
        {
            if (!_inserted)
            {
                Insert();
                _inserted = true;
            }
        }
        finally
        {
            _ = _insertion.Release();
        }
        return _dataSet;
    }

    internal async Task InsertAsync(CancellationToken cancellationToken)
    {
        await _insertion.WaitAsync(cancellationToken);
        try
        {
            if (!_inserted)
            {
                if (_connection is DbConnection connection)
                {
                    await InsertAsync(connection, cancellationToken);
                }
                else
                {
                    Insert();
                }
                _inserted = true;
            }
        }
        finally
        {
            _ = _insertion.Release();
        }
    }

    private void Insert()
    {
        IReadOnlyCollection<IRow> rows = [.. _rows];
        if (rows.Count > 0)
        {
            using IDbCommand command = _connection.CreateCommand();
            command.CommandText = Statement(rows);
            _ = command.ExecuteNonQuery();
        }
    }

    private async Task InsertAsync(
        DbConnection connection,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyCollection<IRow> rows = [.. _rows];
        if (rows.Count > 0)
        {
            await using DbCommand command = connection.CreateCommand();
            command.CommandText = Statement(rows);
            _ = await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private string Statement(IReadOnlyCollection<IRow> rows)
    {
        return new InsertStatement(
            new TrimmedHash(new HexString(new TableHash(_dataSet.TableSchema))),
            _schemaName,
            rows
        ).TextValue;
    }
}
