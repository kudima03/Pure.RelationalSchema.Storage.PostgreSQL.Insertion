using System.Collections;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using Pure.Collections.Generic;
using Pure.Primitives.String.Operations;
using Pure.RelationalSchema.Abstractions.Schema;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.HashCodes;
using Pure.RelationalSchema.Storage.Abstractions;
using Pure.RelationalSchema.Storage.PostgreSQL.Abstractions;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Insertion;

public sealed record PostgreSqlStoredSchemaDataSetWithInsertedRows
    : IPostgreSqlStoredSchemaDataSet
{
    private readonly IReadOnlyList<KeyValuePair<ITable, IStoredTableDataSet>> _runs;

    private readonly IReadOnlyDictionary<ITable, IStoredTableDataSet> _tablesDatasets;

    public PostgreSqlStoredSchemaDataSetWithInsertedRows(
        IPostgreSqlStoredSchemaDataSet dataset,
        IEnumerable<IGrouping<ITable, IRow>> rows
    )
        : this(dataset.Schema, Runs(dataset, rows), dataset.Connection) { }

    private PostgreSqlStoredSchemaDataSetWithInsertedRows(
        ISchema schema,
        IReadOnlyList<
            KeyValuePair<ITable, PostgreSqlStoredTableDataSetWithInsertedRows>
        > runs,
        IDbConnection connection
    )
    {
        _runs =
        [
            .. runs.Select(run => new KeyValuePair<ITable, IStoredTableDataSet>(
                run.Key,
                run.Value
            )),
        ];
        _tablesDatasets = new OrderedDictionary<
            IGrouping<ITable, PostgreSqlStoredTableDataSetWithInsertedRows>,
            ITable,
            IStoredTableDataSet
        >(
            [
                .. new Lookup<
                    KeyValuePair<ITable, PostgreSqlStoredTableDataSetWithInsertedRows>,
                    ITable,
                    PostgreSqlStoredTableDataSetWithInsertedRows
                >(runs, run => run.Key, run => run.Value, table => new TableHash(table)),
            ],
            table => table.Key,
            table =>
                table.Skip(1).Any()
                    ? new PostgreSqlStoredTableDataSetWithInsertedRuns([.. table])
                    : table.Single(),
            table => new TableHash(table)
        );
        Connection = connection;
        Schema = schema;
    }

    public IDbConnection Connection { get; }

    public IStoredTableDataSet this[ITable key] => _tablesDatasets[key];

    public IEnumerable<ITable> Keys => _runs.Select(run => run.Key);

    public IEnumerable<IStoredTableDataSet> Values => _runs.Select(run => run.Value);

    public ISchema Schema { get; }

    public int Count => _runs.Count;

    public IEnumerator<KeyValuePair<ITable, IStoredTableDataSet>> GetEnumerator()
    {
        return _runs.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public bool ContainsKey(ITable key)
    {
        return _tablesDatasets.ContainsKey(key);
    }

    public bool TryGetValue(
        ITable key,
        [MaybeNullWhen(false)] out IStoredTableDataSet value
    )
    {
        return _tablesDatasets.TryGetValue(key, out value);
    }

    public bool Equals(PostgreSqlStoredSchemaDataSetWithInsertedRows? other)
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
        Justification = "Replaces the generated PrintMembers, which reads the properties;"
            + " formatting is not supported, as with ToString."
    )]
    private bool PrintMembers(StringBuilder builder)
    {
        throw new NotSupportedException();
    }

    private static IReadOnlyList<
        KeyValuePair<ITable, PostgreSqlStoredTableDataSetWithInsertedRows>
    > Runs(
        IPostgreSqlStoredSchemaDataSet dataset,
        IEnumerable<IGrouping<ITable, IRow>> rows
    )
    {
        List<List<IGrouping<ITable, IRow>>> runs = [];
        foreach (IGrouping<ITable, IRow> grouping in rows)
        {
            if (
                runs.Count > 0
                && new TableHash(runs[^1][0].Key).SequenceEqual(
                    new TableHash(grouping.Key)
                )
            )
            {
                runs[^1].Add(grouping);
            }
            else
            {
                runs.Add([grouping]);
            }
        }
        return
        [
            .. runs.Select(run => new KeyValuePair<
                ITable,
                PostgreSqlStoredTableDataSetWithInsertedRows
            >(
                run[0].Key,
                new PostgreSqlStoredTableDataSetWithInsertedRows(
                    dataset[run[0].Key],
                    dataset.Connection,
                    new TrimmedHash(new HexString(new SchemaHash(dataset.Schema))),
                    run.SelectMany(grouping => grouping)
                )
            )),
        ];
    }
}
