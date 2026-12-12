using System.Collections;
using System.Globalization;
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
            IReadOnlyCollection<string> columns =
            [
                .. _rows
                    .SelectMany(x => x.Cells.Keys)
                    .Select(x => new HexString(new ColumnHash(x)).TextValue)
                    .Distinct(),
            ];

            IEnumerable<IReadOnlyDictionary<string, IString>> literals = _rows.Select(x =>
                x.Cells.ToDictionary<KeyValuePair<IColumn, ICell>, string, IString>(
                    c => new HexString(new ColumnHash(c.Key)).TextValue,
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

            IString table = new JoinedString(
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
            );

            // VALUES cannot express rows without cells, and DEFAULT VALUES inserts
            // only one, so the rows come from a SELECT of as many rows without columns.
            if (columns.Count == 0)
            {
                string count = _rows.Count().ToString(CultureInfo.InvariantCulture);
                return new WhitespaceJoinedString(
                    new String("INSERT INTO"),
                    table,
                    new String($"SELECT FROM generate_series(1, {count});")
                ).TextValue;
            }

            return new WhitespaceJoinedString(
                new String("INSERT INTO"),
                table,
                new WrappedString(
                    new LeftRoundBracketString(),
                    new JoinedString(
                        new ConcatenatedString(new CommaString(), new WhitespaceString()),
                        columns.Select(x => new WrappedString(
                            new DoubleQuoteString(),
                            new TrimmedHash(new String(x))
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
                                columns.Select(c =>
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
}
