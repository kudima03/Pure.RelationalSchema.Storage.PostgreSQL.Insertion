using Npgsql;
using Pure.Collections.Generic;
using Pure.HashCodes.Abstractions;
using Pure.Primitives.String.Operations;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.Abstractions.ColumnType;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.ColumnType;
using Pure.RelationalSchema.HashCodes;
using Pure.RelationalSchema.Storage.Abstractions;
using Pure.RelationalSchema.Storage.PostgreSQL.Abstractions;
using Pure.RelationalSchema.Storage.PostgreSQL.Insertion.Tests.Fakes;
using String = Pure.Primitives.String.String;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Insertion.Tests;

using Column = Column.Column;

public sealed record PostgreSqlStoredSchemaDataSetWithInsertedRowsTests
    : IAsyncLifetime,
        IDisposable
{
    private const string Moment = "2001-02-03 04:05:06";

    private DatabaseFixture? _fixture;

    [Fact]
    public void InsertMultipleRows()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirRandomRows(schema.Keys)
            );

        Touch(dataSet);

        Assert.Equal(300, schema.Keys.Sum(_fixture!.RowCount));
    }

    [Fact]
    public void InsertDuplicateRowsAsGiven()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirDefaultRows(schema.Keys)
            );

        Touch(dataSet);

        Assert.All(schema.Keys, table => Assert.Equal(100, _fixture!.RowCount(table)));
    }

    [Fact]
    public void InsertRowsThatTheWrappedDataSetAlreadyContains()
    {
        IPostgreSqlStoredSchemaDataSet schema = new FakeStoredSchemaDataSet(
            _fixture!.Schema,
            _fixture.Connection,
            table => new DefaultRowsForTable(table).Take(1)
        );

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirDefaultRows(schema.Keys)
            );

        Touch(dataSet);

        Assert.All(schema.Keys, table => Assert.Equal(100, _fixture.RowCount(table)));
    }

    [Fact]
    public void InsertsNothingForEmptyGrouping()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = schema.Keys.First();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [new Grouping(table, [])]
            );

        Touch(dataSet);

        Assert.Equal(0, _fixture!.RowCount(table));
    }

    [Fact]
    public void InsertsOnlyOnce()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = schema.Keys.First();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirDefaultRows([table])
            );

        _ = dataSet[table].TableSchema;
        _ = dataSet[table].ElementType;
        _ = dataSet[table].AsEnumerable().Count();

        Assert.Equal(100, _fixture!.RowCount(table));
    }

    [Fact]
    public void DoesNotInsertBeforeFirstAccess()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();

        _ = new PostgreSqlStoredSchemaDataSetWithInsertedRows(
            schema,
            new TablesAndTheirDefaultRows(schema.Keys)
        );

        Assert.All(schema.Keys, table => Assert.Equal(0, _fixture!.RowCount(table)));
    }

    [Fact]
    public void InsertsNothingIntoTablesOutsideOfGroupings()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable included = schema.Keys.First();
        ITable untouched = schema.Keys.Last();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirRandomRows([included])
            );

        Touch(dataSet);

        Assert.Equal(100, _fixture!.RowCount(included));
        Assert.Equal(0, _fixture.RowCount(untouched));
    }

    [Theory]
    [InlineData("O'Brien")]
    [InlineData("''")]
    [InlineData("back\\slash")]
    [InlineData("\\'); SELECT 1; --")]
    [InlineData("x'); SELECT 1; --")]
    [InlineData("line\nbreak\ttab")]
    public void InsertValueVerbatim(string value)
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithStringColumn(schema);

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [new Grouping(table, new DefaultRowWithStringValue(table, new String(value)))]
            );

        Touch(dataSet);

        Assert.Equal([value], _fixture!.Values(table, StringColumn(table)));
    }

    [Fact]
    public void DoesNotExecuteSqlInjectedThroughValue()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithStringColumn(schema);
        string value =
            $"x'); DROP TABLE \"{TrimmedHex(new SchemaHash(schema.Schema))}\""
            + $".\"{TrimmedHex(new TableHash(table))}\"; --";

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [new Grouping(table, new DefaultRowWithStringValue(table, new String(value)))]
            );

        Touch(dataSet);

        Assert.Equal([value], _fixture!.Values(table, StringColumn(table)));
    }

    [Fact]
    public void InsertsEachValueIntoItsColumnWhenRowsOrderCellsDifferently()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithIntColumn(schema);
        IColumn flag = ColumnOfType<BoolColumnType>(table);
        IColumn moment = ColumnOfType<DateTimeColumnType>(table);
        IColumn number = ColumnOfType<IntColumnType>(table);
        IColumn big = ColumnOfType<LongColumnType>(table);

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [
                    new Grouping(
                        table,
                        [
                            RowOf(
                                (flag, "true"),
                                (moment, Moment),
                                (number, "1"),
                                (big, "2")
                            ),
                            RowOf(
                                (flag, "false"),
                                (moment, Moment),
                                (big, "4"),
                                (number, "3")
                            ),
                        ]
                    ),
                ]
            );

        Touch(dataSet);

        Assert.Equal(["1", "3"], _fixture!.Values(table, number));
        Assert.Equal(["2", "4"], _fixture.Values(table, big));
    }

    [Fact]
    public void InsertsRowWhoseCellsAreInReverseOrderOfEarlierRow()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithIntColumn(schema);
        IColumn flag = ColumnOfType<BoolColumnType>(table);
        IColumn moment = ColumnOfType<DateTimeColumnType>(table);
        IColumn number = ColumnOfType<IntColumnType>(table);
        IColumn big = ColumnOfType<LongColumnType>(table);

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [
                    new Grouping(
                        table,
                        [
                            RowOf(
                                (flag, "true"),
                                (moment, Moment),
                                (number, "1"),
                                (big, "2")
                            ),
                            RowOf(
                                (big, "4"),
                                (number, "3"),
                                (moment, Moment),
                                (flag, "false")
                            ),
                        ]
                    ),
                ]
            );

        Touch(dataSet);

        Assert.Equal(["true", "false"], _fixture!.Values(table, flag));
        Assert.Equal([Moment, Moment], _fixture.Values(table, moment));
        Assert.Equal(["1", "3"], _fixture.Values(table, number));
        Assert.Equal(["2", "4"], _fixture.Values(table, big));
    }

    [Fact]
    public void MatchesColumnsOfDifferentRowsByHash()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithIntColumn(schema);
        IColumn flag = ColumnOfType<BoolColumnType>(table);
        IColumn moment = ColumnOfType<DateTimeColumnType>(table);
        IColumn number = ColumnOfType<IntColumnType>(table);
        IColumn big = ColumnOfType<LongColumnType>(table);

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [
                    new Grouping(
                        table,
                        [
                            RowOf(
                                (flag, "true"),
                                (moment, Moment),
                                (number, "1"),
                                (big, "2")
                            ),
                            RowOf(
                                (new Column(big.Name, big.Type), "4"),
                                (new Column(flag.Name, flag.Type), "false"),
                                (new Column(number.Name, number.Type), "3"),
                                (new Column(moment.Name, moment.Type), Moment)
                            ),
                        ]
                    ),
                ]
            );

        Touch(dataSet);

        Assert.Equal(["true", "false"], _fixture!.Values(table, flag));
        Assert.Equal(["1", "3"], _fixture.Values(table, number));
        Assert.Equal(["2", "4"], _fixture.Values(table, big));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsRowWithoutCellForNotNullColumnOfAnotherRow(bool partialRowFirst)
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithIntColumn(schema);
        IColumn flag = ColumnOfType<BoolColumnType>(table);
        IColumn moment = ColumnOfType<DateTimeColumnType>(table);
        IColumn number = ColumnOfType<IntColumnType>(table);
        IColumn big = ColumnOfType<LongColumnType>(table);
        IRow full = RowOf((flag, "true"), (moment, Moment), (number, "1"), (big, "2"));
        IRow partial = RowOf((flag, "true"), (moment, Moment), (big, "4"));

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [new Grouping(table, partialRowFirst ? [partial, full] : [full, partial])]
            );

        PostgresException exception = Assert.Throws<PostgresException>(() =>
            Touch(dataSet)
        );

        Assert.Equal(PostgresErrorCodes.NotNullViolation, exception.SqlState);
        Assert.Equal(0, _fixture!.RowCount(table));
    }

    [Fact]
    public void InsertsColumnDefaultForRowWithoutCellForColumnOfAnotherRow()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithIntColumn(schema);
        IColumn flag = ColumnOfType<BoolColumnType>(table);
        IColumn moment = ColumnOfType<DateTimeColumnType>(table);
        IColumn number = ColumnOfType<IntColumnType>(table);
        IColumn big = ColumnOfType<LongColumnType>(table);
        _fixture!.SetDefault(table, number, "7");

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [
                    new Grouping(
                        table,
                        [
                            RowOf(
                                (flag, "true"),
                                (moment, Moment),
                                (number, "1"),
                                (big, "2")
                            ),
                            RowOf((big, "4"), (flag, "false"), (moment, Moment)),
                        ]
                    ),
                ]
            );

        Touch(dataSet);

        Assert.Equal(["true", "false"], _fixture.Values(table, flag));
        Assert.Equal(["1", "7"], _fixture.Values(table, number));
        Assert.Equal(["2", "4"], _fixture.Values(table, big));
    }

    [Fact]
    public void RejectsRowWithCellForColumnOutsideOfTable()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithIntColumn(schema);
        IColumn flag = ColumnOfType<BoolColumnType>(table);
        IColumn moment = ColumnOfType<DateTimeColumnType>(table);
        IColumn number = ColumnOfType<IntColumnType>(table);
        IColumn big = ColumnOfType<LongColumnType>(table);
        IColumn foreign = new Column(new String("Foreign"), new IntColumnType());

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [
                    new Grouping(
                        table,
                        [
                            RowOf(
                                (flag, "true"),
                                (moment, Moment),
                                (number, "1"),
                                (big, "2")
                            ),
                            RowOf(
                                (flag, "true"),
                                (moment, Moment),
                                (number, "3"),
                                (big, "4"),
                                (foreign, "5")
                            ),
                        ]
                    ),
                ]
            );

        PostgresException exception = Assert.Throws<PostgresException>(() =>
            Touch(dataSet)
        );

        Assert.Equal(PostgresErrorCodes.UndefinedColumn, exception.SqlState);
        Assert.Equal(0, _fixture!.RowCount(table));
    }

    [Fact]
    public void RejectsRowWithTwoCellsForOneColumn()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithIntColumn(schema);
        IColumn flag = ColumnOfType<BoolColumnType>(table);
        IColumn moment = ColumnOfType<DateTimeColumnType>(table);
        IColumn number = ColumnOfType<IntColumnType>(table);
        IColumn big = ColumnOfType<LongColumnType>(table);

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [
                    new Grouping(
                        table,
                        [
                            RowOf(
                                (flag, "true"),
                                (moment, Moment),
                                (number, "1"),
                                (big, "2"),
                                (new Column(number.Name, number.Type), "3")
                            ),
                        ]
                    ),
                ]
            );

        _ = Assert.Throws<ArgumentException>(() => Touch(dataSet));
        Assert.Equal(0, _fixture!.RowCount(table));
    }

    [Fact]
    public async Task AsynchronousEnumerationInsertsOnlyOnce()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = schema.Keys.First();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirDefaultRows([table])
            );

        _ = await dataSet[table].ToArrayAsync();
        _ = await dataSet[table].ToArrayAsync();

        Assert.Equal(100, _fixture!.RowCount(table));
    }

    [Fact]
    public async Task SynchronousReadsAfterAsynchronousEnumerationDoNotInsertAgain()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = schema.Keys.First();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirDefaultRows([table])
            );

        _ = await dataSet[table].ToArrayAsync();
        _ = dataSet[table].Expression;
        _ = dataSet[table].Provider;
        _ = dataSet[table].AsEnumerable().Count();

        Assert.Equal(100, _fixture!.RowCount(table));
    }

    [Fact]
    public async Task AsynchronousEnumerationAfterSynchronousReadDoesNotInsertAgain()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = schema.Keys.First();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirDefaultRows([table])
            );

        _ = dataSet[table].TableSchema;
        _ = await dataSet[table].ToArrayAsync();

        Assert.Equal(100, _fixture!.RowCount(table));
    }

    [Fact]
    public async Task AsynchronousEnumerationInsertsNothingForEmptyGrouping()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = schema.Keys.First();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [new Grouping(table, [])]
            );

        _ = await dataSet[table].ToArrayAsync();

        Assert.Equal(0, _fixture!.RowCount(table));
    }

    [Fact]
    public async Task CancellationReachesTheInsert()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = schema.Keys.First();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirDefaultRows([table])
            );

        using (_fixture!.LockedTable(table))
        {
            using CancellationTokenSource cancellation = new CancellationTokenSource(
                TimeSpan.FromMilliseconds(500)
            );

            OperationCanceledException exception =
                await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                    await dataSet[table].ToArrayAsync(cancellation.Token)
                );

            Assert.Equal(
                PostgresErrorCodes.QueryCanceled,
                Assert.IsType<PostgresException>(exception.InnerException).SqlState
            );
        }

        Assert.Equal(0, _fixture.RowCount(table));
    }

    [Fact]
    public async Task CancelledInsertRunsAgainOnNextRead()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = schema.Keys.First();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirDefaultRows([table])
            );

        using (_fixture!.LockedTable(table))
        {
            using CancellationTokenSource cancellation = new CancellationTokenSource(
                TimeSpan.FromMilliseconds(500)
            );

            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await dataSet[table].ToArrayAsync(cancellation.Token)
            );
        }

        _ = await dataSet[table].ToArrayAsync();

        Assert.Equal(100, _fixture.RowCount(table));
    }

    [Fact]
    public async Task AsynchronousEnumerationInsertsOverConnectionThatIsNotDbConnection()
    {
        IPostgreSqlStoredSchemaDataSet schema = new FakeStoredSchemaDataSet(
            _fixture!.Schema,
            new NonDbConnection(_fixture.Connection),
            _ => []
        );
        ITable table = schema.Keys.First();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirDefaultRows([table])
            );

        _ = await dataSet[table].ToArrayAsync();
        _ = await dataSet[table].ToArrayAsync();

        Assert.Equal(100, _fixture.RowCount(table));
    }

    [Fact]
    public async Task AsynchronousEnumerationYieldsRowsOfWrappedDataSet()
    {
        IPostgreSqlStoredSchemaDataSet schema = new FakeStoredSchemaDataSet(
            _fixture!.Schema,
            _fixture.Connection,
            table => [.. new DefaultRowsForTable(table).Take(3)]
        );
        ITable table = schema.Keys.First();

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                new TablesAndTheirDefaultRows([table])
            );

        Assert.Equal(schema[table].AsEnumerable(), await dataSet[table].ToArrayAsync());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void InsertsEveryRowIntoTableWithoutColumns(int count)
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithoutColumns(schema);

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [new Grouping(table, Enumerable.Repeat(RowOf(), count))]
            );

        Touch(dataSet);

        Assert.Equal(count, _fixture!.RowCount(table));
    }

    [Fact]
    public async Task AsynchronousEnumerationInsertsRowsIntoTableWithoutColumns()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithoutColumns(schema);

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [new Grouping(table, [RowOf(), RowOf()])]
            );

        _ = await dataSet[table].ToArrayAsync();

        Assert.Equal(2, _fixture!.RowCount(table));
    }

    [Fact]
    public void InsertsNothingIntoTableWithoutColumnsForEmptyGrouping()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithoutColumns(schema);

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [new Grouping(table, [])]
            );

        Touch(dataSet);

        Assert.Equal(0, _fixture!.RowCount(table));
    }

    [Fact]
    public void InsertsColumnDefaultsForRowsWithoutCells()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithIntColumn(schema);
        IColumn flag = ColumnOfType<BoolColumnType>(table);
        IColumn moment = ColumnOfType<DateTimeColumnType>(table);
        IColumn number = ColumnOfType<IntColumnType>(table);
        IColumn big = ColumnOfType<LongColumnType>(table);
        _fixture!.SetDefault(table, flag, "true");
        _fixture.SetDefault(table, moment, $"'{Moment}'");
        _fixture.SetDefault(table, number, "7");
        _fixture.SetDefault(table, big, "8");

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [new Grouping(table, [RowOf(), RowOf()])]
            );

        Touch(dataSet);

        Assert.Equal(["true", "true"], _fixture.Values(table, flag));
        Assert.Equal([Moment, Moment], _fixture.Values(table, moment));
        Assert.Equal(["7", "7"], _fixture.Values(table, number));
        Assert.Equal(["8", "8"], _fixture.Values(table, big));
    }

    [Fact]
    public void RejectsRowsWithoutCellsForNotNullColumns()
    {
        IPostgreSqlStoredSchemaDataSet schema = EmptySchema();
        ITable table = TableWithIntColumn(schema);

        IPostgreSqlStoredSchemaDataSet dataSet =
            new PostgreSqlStoredSchemaDataSetWithInsertedRows(
                schema,
                [new Grouping(table, [RowOf()])]
            );

        PostgresException exception = Assert.Throws<PostgresException>(() =>
            Touch(dataSet)
        );

        Assert.Equal(PostgresErrorCodes.NotNullViolation, exception.SqlState);
        Assert.Equal(0, _fixture!.RowCount(table));
    }

    public void Dispose()
    {
        _fixture?.Dispose();
    }

    public Task DisposeAsync()
    {
        Dispose();
        return Task.CompletedTask;
    }

    public Task InitializeAsync()
    {
        _fixture = new DatabaseFixture();
        return Task.CompletedTask;
    }

    private static void Touch(IPostgreSqlStoredSchemaDataSet dataSet)
    {
        foreach (IStoredTableDataSet tableDataSet in dataSet.Values)
        {
            _ = tableDataSet.TableSchema;
        }
    }

    private static ITable TableWithStringColumn(IPostgreSqlStoredSchemaDataSet schema)
    {
        return schema.Keys.Single(x => x.Columns.Any(c => c.Type is StringColumnType));
    }

    private static IColumn StringColumn(ITable table)
    {
        return table.Columns.Single(x => x.Type is StringColumnType);
    }

    private static ITable TableWithIntColumn(IPostgreSqlStoredSchemaDataSet schema)
    {
        return schema.Keys.Single(x => x.Columns.Any(c => c.Type is IntColumnType));
    }

    private static ITable TableWithoutColumns(IPostgreSqlStoredSchemaDataSet schema)
    {
        return schema.Keys.Single(x => !x.Columns.Any());
    }

    private static IColumn ColumnOfType<TColumnType>(ITable table)
        where TColumnType : IColumnType
    {
        return table.Columns.Single(x => x.Type is TColumnType);
    }

    private static IRow RowOf(params (IColumn Column, string Value)[] cells)
    {
        return new Row(
            new OrderedDictionary<(IColumn Column, string Value), IColumn, ICell>(
                cells,
                x => x.Column,
                x => new Cell(new String(x.Value)),
                x => new ColumnHash(x)
            )
        );
    }

    private static string TrimmedHex(IDeterminedHash hash)
    {
        return new HexString(hash).TextValue[..63];
    }

    private FakeStoredSchemaDataSet EmptySchema()
    {
        return new FakeStoredSchemaDataSet(
            _fixture!.Schema,
            _fixture.Connection,
            _ => []
        );
    }
}
