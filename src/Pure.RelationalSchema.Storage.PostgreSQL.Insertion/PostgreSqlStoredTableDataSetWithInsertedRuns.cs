using System.Collections;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Text;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Insertion;

/// <summary>
/// The table dataset of a table whose groupings are separated by groupings of other
/// tables. Every member first runs the <c>INSERT</c> of each run of adjacent groupings
/// of the table, in the given order, each at most once, and then delegates to the
/// wrapped table dataset. The runs of other tables in between are not run.
/// <c>Equals</c>, <c>GetHashCode</c> and <c>ToString</c> throw
/// <see cref="NotSupportedException"/> and never run them.
/// </summary>
internal sealed record PostgreSqlStoredTableDataSetWithInsertedRuns : IStoredTableDataSet
{
    private readonly IReadOnlyList<PostgreSqlStoredTableDataSetWithInsertedRows> _runs;

    public PostgreSqlStoredTableDataSetWithInsertedRuns(
        IReadOnlyList<PostgreSqlStoredTableDataSetWithInsertedRows> runs
    )
    {
        _runs = runs;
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
        foreach (PostgreSqlStoredTableDataSetWithInsertedRows run in _runs)
        {
            await run.InsertAsync(cancellationToken);
        }
        await using IAsyncEnumerator<IRow> rows = _runs[^1].GetAsyncEnumerator(
            cancellationToken
        );
        while (await rows.MoveNextAsync())
        {
            yield return rows.Current;
        }
    }

    public bool Equals(PostgreSqlStoredTableDataSetWithInsertedRuns? other)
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

    private IStoredTableDataSet Inserted()
    {
        foreach (PostgreSqlStoredTableDataSetWithInsertedRows run in _runs)
        {
            _ = run.Inserted();
        }
        return _runs[^1].Inserted();
    }
}
