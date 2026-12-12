using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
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

    public ITable TableSchema => Inserted().TableSchema;

    public Type ElementType => Inserted().ElementType;

    public Expression Expression => Inserted().Expression;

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

    private IStoredTableDataSet Inserted()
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

    private async Task InsertAsync(CancellationToken cancellationToken)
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
        if (_rows.Any())
        {
            using IDbCommand command = _connection.CreateCommand();
            command.CommandText = Statement();
            _ = command.ExecuteNonQuery();
        }
    }

    private async Task InsertAsync(
        DbConnection connection,
        CancellationToken cancellationToken
    )
    {
        if (_rows.Any())
        {
            await using DbCommand command = connection.CreateCommand();
            command.CommandText = Statement();
            _ = await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private string Statement()
    {
        return new InsertStatement(
            new TrimmedHash(new HexString(new TableHash(_dataSet.TableSchema))),
            _schemaName,
            _rows
        ).TextValue;
    }
}
