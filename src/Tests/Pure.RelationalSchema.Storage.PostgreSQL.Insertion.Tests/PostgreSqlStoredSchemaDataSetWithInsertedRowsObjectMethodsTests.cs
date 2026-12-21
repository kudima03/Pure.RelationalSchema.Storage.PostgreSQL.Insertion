using System.Diagnostics;
using System.Reflection;
using System.Text;
using Pure.RelationalSchema.Storage.Abstractions;
using Pure.RelationalSchema.Storage.PostgreSQL.Insertion.Tests.Fakes;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Insertion.Tests;

public sealed record PostgreSqlStoredSchemaDataSetWithInsertedRowsObjectMethodsTests
    : IAsyncLifetime,
        IDisposable
{
    private DatabaseFixture? _fixture;

    [Fact]
    public void ThrowsOnToStringWithoutInserting()
    {
        _ = Assert.Throws<NotSupportedException>(() => DataSet().ToString());
        AssertNothingInserted();
    }

    [Fact]
    public void ThrowsOnGetHashCodeWithoutInserting()
    {
        _ = Assert.Throws<NotSupportedException>(() => DataSet().GetHashCode());
        AssertNothingInserted();
    }

    [Fact]
    public void ThrowsOnEqualsWithoutInserting()
    {
        _ = Assert.Throws<NotSupportedException>(() => DataSet().Equals(DataSet()));
        AssertNothingInserted();
    }

    [Fact]
    public void ThrowsOnPrintMembersWithoutInserting()
    {
        AssertPrintMembersThrows(DataSet());
        AssertNothingInserted();
    }

    [Fact]
    public void ThrowsOnTableToStringWithoutInserting()
    {
        _ = Assert.Throws<NotSupportedException>(() => TableDataSet().ToString());
        AssertNothingInserted();
    }

    [Fact]
    public void ThrowsOnTableStringInterpolationWithoutInserting()
    {
        IStoredTableDataSet dataSet = TableDataSet();

        _ = Assert.Throws<NotSupportedException>(() => $"{dataSet}");
        AssertNothingInserted();
    }

    [Fact]
    public void ThrowsOnTableGetHashCodeWithoutInserting()
    {
        _ = Assert.Throws<NotSupportedException>(() => TableDataSet().GetHashCode());
        AssertNothingInserted();
    }

    [Fact]
    public void ThrowsOnTableEqualsWithoutInserting()
    {
        _ = Assert.Throws<NotSupportedException>(() =>
            TableDataSet().Equals(TableDataSet())
        );
        AssertNothingInserted();
    }

    [Fact]
    public void ThrowsOnTableEqualsWithItself()
    {
        IStoredTableDataSet dataSet = TableDataSet();

        _ = Assert.Throws<NotSupportedException>(() => dataSet.Equals(dataSet));
        AssertNothingInserted();
    }

    [Fact]
    public void ThrowsOnTableEqualsWithNull()
    {
        _ = Assert.Throws<NotSupportedException>(() => TableDataSet().Equals(null));
        AssertNothingInserted();
    }

    [Fact]
    public void ThrowsOnTableEqualsWithAnotherType()
    {
        _ = Assert.Throws<NotSupportedException>(() =>
            TableDataSet().Equals(new object())
        );
        AssertNothingInserted();
    }

    [Fact]
    public void ThrowsOnTablePrintMembersWithoutInserting()
    {
        AssertPrintMembersThrows(TableDataSet());
        AssertNothingInserted();
    }

    [Theory]
    [InlineData(nameof(IStoredTableDataSet.TableSchema))]
    [InlineData(nameof(IStoredTableDataSet.ElementType))]
    [InlineData(nameof(IStoredTableDataSet.Expression))]
    [InlineData(nameof(IStoredTableDataSet.Provider))]
    public void HidesTablePropertyFromDebugger(string property)
    {
        Assert.Equal(
            DebuggerBrowsableState.Never,
            TableDataSet()
                .GetType()
                .GetProperty(property)!
                .GetCustomAttribute<DebuggerBrowsableAttribute>()!
                .State
        );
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

    private static void AssertPrintMembersThrows(object dataSet)
    {
        MethodInfo printMembers = dataSet
            .GetType()
            .GetMethod("PrintMembers", BindingFlags.Instance | BindingFlags.NonPublic)!;

        TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
            () => printMembers.Invoke(dataSet, [new StringBuilder()])
        );
        _ = Assert.IsType<NotSupportedException>(exception.InnerException);
    }

    private void AssertNothingInserted()
    {
        Assert.All(_fixture!.Schema.Tables, table => Assert.Equal(0, _fixture.RowCount(table)));
    }

    private IStoredTableDataSet TableDataSet()
    {
        return DataSet()[_fixture!.Schema.Tables.First()];
    }

    private PostgreSqlStoredSchemaDataSetWithInsertedRows DataSet()
    {
        FakeStoredSchemaDataSet schema = new FakeStoredSchemaDataSet(
            _fixture!.Schema,
            _fixture.Connection,
            table => []
        );
        return new PostgreSqlStoredSchemaDataSetWithInsertedRows(
            schema,
            new TablesAndTheirRandomRows(schema.Keys)
        );
    }
}
