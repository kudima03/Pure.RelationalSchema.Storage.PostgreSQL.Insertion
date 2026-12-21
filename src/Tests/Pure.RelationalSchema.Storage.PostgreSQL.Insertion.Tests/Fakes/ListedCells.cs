using System.Collections;
using System.Diagnostics.CodeAnalysis;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.Storage.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Insertion.Tests.Fakes;

/// <summary>
/// Cells that enumerate exactly as listed, duplicate columns included, which
/// <c>Pure.Collections.Generic</c> dictionaries reject. Lookups are not supported.
/// </summary>
internal sealed record ListedCells : IReadOnlyDictionary<IColumn, ICell>
{
    private readonly IReadOnlyCollection<KeyValuePair<IColumn, ICell>> _cells;

    public ListedCells(IReadOnlyCollection<KeyValuePair<IColumn, ICell>> cells)
    {
        _cells = cells;
    }

    public ICell this[IColumn key] => throw new NotSupportedException();

    public IEnumerable<IColumn> Keys => _cells.Select(x => x.Key);

    public IEnumerable<ICell> Values => _cells.Select(x => x.Value);

    public int Count => _cells.Count;

    public bool ContainsKey(IColumn key)
    {
        throw new NotSupportedException();
    }

    public bool TryGetValue(IColumn key, [MaybeNullWhen(false)] out ICell value)
    {
        throw new NotSupportedException();
    }

    public IEnumerator<KeyValuePair<IColumn, ICell>> GetEnumerator()
    {
        return _cells.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
