using System.Collections;
using Pure.Primitives.Abstractions.Char;
using Pure.Primitives.Abstractions.String;
using Pure.Primitives.String;
using Pure.Primitives.String.Operations;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.Abstractions.Schema;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.HashCodes;
using Pure.RelationalSchema.Storage.Abstractions;
using Char = Pure.Primitives.Char.Char;
using String = Pure.Primitives.String.String;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Insertion;

internal sealed record InsertStatement : IString
{
    private readonly IString _tableName;

    private readonly IString _schemaName;

    private readonly IEnumerable<IRow> _rows;

    public InsertStatement(ITable table, ISchema schema, IEnumerable<IRow> rows)
        : this(
            new HexString(new TableHash(table)),
            new HexString(new SchemaHash(schema)),
            rows
        )
    { }

    public InsertStatement(IString tableName, IString schemaName, IEnumerable<IRow> rows)
    {
        _tableName = tableName;
        _schemaName = schemaName;
        _rows = rows;
    }

    public string TextValue
    {
        get
        {
            IReadOnlyCollection<IReadOnlyDictionary<IColumn, ICell>> rows =
            [
                .. _rows.Select(x => x.Cells),
            ];

            IReadOnlyCollection<IColumn> columns =
            [
                .. rows.SelectMany(x => x.Keys).DistinctBy(Identity),
            ];

            IReadOnlyCollection<(string Name, string TypeName)> identities =
            [
                .. columns.Select(Identity),
            ];

            IEnumerable<
                IReadOnlyDictionary<(string Name, string TypeName), IString>
            > literals = rows.Select(x =>
                x.ToDictionary<
                    KeyValuePair<IColumn, ICell>,
                    (string Name, string TypeName),
                    IString
                >(
                    c => Identity(c.Key),
                    c => new ConcatenatedString(
                        new String("E"),
                        new WrappedString(
                            new SingleQuoteString(),
                            new String(
                                c.Value.Value.TextValue.Replace("\\", "\\\\")
                                    .Replace("'", "''")
                            )
                        )
                    )
                )
            );

            return new WhitespaceJoinedString(
                new String("INSERT INTO"),
                new JoinedString(
                    new DotString(),
                    [
                        new WrappedString(
                            new DoubleQuoteString(),
                            new TrimmedHash(_schemaName)
                        ),
                        new WrappedString(
                            new DoubleQuoteString(),
                            new TrimmedHash(_tableName)
                        ),
                    ]
                ),
                new WrappedString(
                    new LeftRoundBracketString(),
                    new JoinedString(
                        new ConcatenatedString(new CommaString(), new WhitespaceString()),
                        columns.Select(x => new WrappedString(
                            new DoubleQuoteString(),
                            new TrimmedHash(new HexString(new ColumnHash(x)))
                        ))
                    ),
                    new RightRoundBracketString()
                ),
                new String("VALUES"),
                new ConcatenatedString(
                    new JoinedString(
                        new ConcatenatedString(new CommaString(), new WhitespaceString()),
                        literals.Select(x => new WrappedString(
                            new LeftRoundBracketString(),
                            new JoinedString(
                                new ConcatenatedString(
                                    new CommaString(),
                                    new WhitespaceString()
                                ),
                                identities.Select(c =>
                                    x.GetValueOrDefault(c, new String("DEFAULT"))
                                )
                            ),
                            new RightRoundBracketString()
                        ))
                    ),
                    new SemicolonString()
                )
            ).TextValue;
        }
    }

    public IEnumerator<IChar> GetEnumerator()
    {
        return TextValue.Select(x => new Char(x)).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    /// <summary>
    /// What <see cref="ColumnHash"/> is computed from, so it tells columns apart as
    /// the hash does, without computing it.
    /// </summary>
    private static (string Name, string TypeName) Identity(IColumn column)
    {
        return (column.Name.TextValue, column.Type.Name.TextValue);
    }
}
