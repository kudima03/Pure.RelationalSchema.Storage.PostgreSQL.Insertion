using System.Data;
using Npgsql;
using Pure.Collections.Generic;
using Pure.HashCodes.Abstractions;
using Pure.Primitives.String.Operations;
using Pure.RelationalSchema.Abstractions.Column;
using Pure.RelationalSchema.Abstractions.Schema;
using Pure.RelationalSchema.Abstractions.Table;
using Pure.RelationalSchema.ColumnType;
using Pure.RelationalSchema.HashCodes;
using Pure.RelationalSchema.Storage.Abstractions;
using Pure.RelationalSchema.Storage.PostgreSQL.Abstractions;
using Pure.RelationalSchema.Storage.PostgreSQL.Insertion.Tests.Fakes;
using String = Pure.Primitives.String.String;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Insertion.Tests;

using Column = Column.Column;
using Schema = Schema.Schema;
using Table = Table.Table;

/// <summary>
/// A parent table and a child table whose <c>ParentId</c> references the parent's
/// <c>Id</c>, created with raw SQL in a schema of their own. The container is shared by
/// the tests of this class; each test starts with both tables emptied.
/// </summary>
public sealed record PostgreSqlStoredSchemaDataSetWithInsertedRowsForeignKeyTests
    : IClassFixture<DatabaseFixture>
{
    private const int MaxIdentifierLength = 63;

    private static readonly IColumn Id = new Column(
        new String("Id"),
        new IntColumnType()
    );

    private static readonly IColumn ParentId = new Column(
        new String("ParentId"),
        new IntColumnType()
    );

    private static readonly ITable Parent = new Table(new String("Parent"), [Id], []);

    private static readonly ITable Child = new Table(
        new String("Child"),
        [Id, ParentId],
        []
    );

    private static readonly ISchema RelatedSchema = new Schema(
        new String("Related"),
        [Parent, Child],
        []
    );

    private readonly DatabaseFixture _fixture;

    public PostgreSqlStoredSchemaDataSetWithInsertedRowsForeignKeyTests(
        DatabaseFixture fixture
    )
    {
        _fixture = fixture;
        string id = $"\"{Trimmed(new ColumnHash(Id))}\"";
        Execute(
            $"CREATE SCHEMA IF NOT EXISTS \"{Trimmed(new SchemaHash(RelatedSchema))}\";"
        );
        Execute(
            $"CREATE TABLE IF NOT EXISTS {Name(Parent)} "
                + $"({id} integer NOT NULL PRIMARY KEY);"
        );
        Execute(
            $"CREATE TABLE IF NOT EXISTS {Name(Child)} ({id} integer NOT NULL, "
                + $"\"{Trimmed(new ColumnHash(ParentId))}\" integer NOT NULL "
                + $"REFERENCES {Name(Parent)} ({id}));"
        );
        Execute($"TRUNCATE {Name(Child)}, {Name(Parent)};");
    }

    [Fact]
    public void InsertsSeparatedGroupingsInGivenOrderWhenValuesAreRead()
    {
        Execute($"INSERT INTO {Name(Parent)} VALUES (1);");
        IPostgreSqlStoredSchemaDataSet dataSet = DataSet(
            [
                new Grouping(Child, [ChildRow(10, 1)]),
                new Grouping(Parent, [ParentRow(2)]),
                new Grouping(Child, [ChildRow(11, 2)]),
            ]
        );

        foreach (IStoredTableDataSet tableDataSet in dataSet.Values)
        {
            _ = tableDataSet.TableSchema;
        }

        Assert.Equal(2, Count(Parent));
        Assert.Equal(2, Count(Child));
    }

    [Fact]
    public void InsertsSeparatedGroupingsInGivenOrderWhenEnumerated()
    {
        Execute($"INSERT INTO {Name(Parent)} VALUES (1);");
        IPostgreSqlStoredSchemaDataSet dataSet = DataSet(
            [
                new Grouping(Child, [ChildRow(10, 1)]),
                new Grouping(Parent, [ParentRow(2)]),
                new Grouping(Child, [ChildRow(11, 2)]),
            ]
        );

        foreach (KeyValuePair<ITable, IStoredTableDataSet> pair in dataSet)
        {
            _ = pair.Value.AsEnumerable().Count();
        }

        Assert.Equal(2, Count(Parent));
        Assert.Equal(2, Count(Child));
    }

    [Fact]
    public async Task InsertsSeparatedGroupingsInGivenOrderWhenEnumeratedAsynchronously()
    {
        Execute($"INSERT INTO {Name(Parent)} VALUES (1);");
        IPostgreSqlStoredSchemaDataSet dataSet = DataSet(
            [
                new Grouping(Child, [ChildRow(10, 1)]),
                new Grouping(Parent, [ParentRow(2)]),
                new Grouping(Child, [ChildRow(11, 2)]),
            ]
        );

        foreach (IStoredTableDataSet tableDataSet in dataSet.Values)
        {
            _ = await tableDataSet.ToArrayAsync();
        }

        Assert.Equal(2, Count(Parent));
        Assert.Equal(2, Count(Child));
    }

    [Fact]
    public void InsertsChildReferencingEarlierGroupingOfParent()
    {
        IPostgreSqlStoredSchemaDataSet dataSet = DataSet(
            [
                new Grouping(Parent, [ParentRow(1)]),
                new Grouping(Child, [ChildRow(10, 1)]),
                new Grouping(Parent, [ParentRow(2)]),
            ]
        );

        foreach (IStoredTableDataSet tableDataSet in dataSet.Values)
        {
            _ = tableDataSet.TableSchema;
        }

        Assert.Equal(2, Count(Parent));
        Assert.Equal(1, Count(Child));
    }

    [Fact]
    public void RejectsChildReferencingLaterGroupingOfParent()
    {
        IPostgreSqlStoredSchemaDataSet dataSet = DataSet(
            [
                new Grouping(Parent, [ParentRow(1)]),
                new Grouping(Child, [ChildRow(10, 2)]),
                new Grouping(Parent, [ParentRow(2)]),
            ]
        );

        PostgresException exception = Assert.Throws<PostgresException>(() =>
        {
            foreach (IStoredTableDataSet tableDataSet in dataSet.Values)
            {
                _ = tableDataSet.TableSchema;
            }
        });

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, exception.SqlState);
        Assert.Equal(1, Count(Parent));
        Assert.Equal(0, Count(Child));
    }

    private static IRow ParentRow(int id)
    {
        return RowOf((Id, id.ToString()));
    }

    private static IRow ChildRow(int id, int parentId)
    {
        return RowOf((Id, id.ToString()), (ParentId, parentId.ToString()));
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

    private static string Name(ITable table)
    {
        return $"\"{Trimmed(new SchemaHash(RelatedSchema))}\""
            + $".\"{Trimmed(new TableHash(table))}\"";
    }

    private static string Trimmed(IDeterminedHash hash)
    {
        string name = new HexString(hash).TextValue;
        return name[..Math.Min(MaxIdentifierLength, name.Length)];
    }

    private IPostgreSqlStoredSchemaDataSet DataSet(
        IEnumerable<IGrouping<ITable, IRow>> groupings
    )
    {
        return new PostgreSqlStoredSchemaDataSetWithInsertedRows(
            new FakeStoredSchemaDataSet(RelatedSchema, _fixture.Connection, _ => []),
            groupings
        );
    }

    private long Count(ITable table)
    {
        using IDbCommand command = _fixture.Connection.CreateCommand();
        command.CommandText = $"SELECT count(*) FROM {Name(table)};";
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private void Execute(string sql)
    {
        using IDbCommand command = _fixture.Connection.CreateCommand();
        command.CommandText = sql;
        _ = command.ExecuteNonQuery();
    }
}
