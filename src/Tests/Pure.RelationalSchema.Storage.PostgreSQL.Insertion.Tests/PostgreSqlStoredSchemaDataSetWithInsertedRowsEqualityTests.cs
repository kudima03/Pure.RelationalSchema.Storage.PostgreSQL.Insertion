using Npgsql;
using Pure.RelationalSchema.Storage.PostgreSQL.Insertion.Tests.Fakes;
using String = Pure.Primitives.String.String;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Insertion.Tests;

using Schema = Schema.Schema;

public sealed record PostgreSqlStoredSchemaDataSetWithInsertedRowsEqualityTests
{
    [Fact]
    public void ThrowsExceptionOnEquals()
    {
        PostgreSqlStoredSchemaDataSetWithInsertedRows dataSet = DataSet();

        _ = Assert.Throws<NotSupportedException>(() => dataSet.Equals(dataSet));
    }

    [Fact]
    public void ThrowsExceptionOnEqualsWithAnotherType()
    {
        _ = Assert.Throws<NotSupportedException>(() => DataSet().Equals(new object()));
    }

    [Fact]
    public void ThrowsExceptionOnGetHashCode()
    {
        _ = Assert.Throws<NotSupportedException>(() => DataSet().GetHashCode());
    }

    [Fact]
    public void ThrowsExceptionOnToString()
    {
        _ = Assert.Throws<NotSupportedException>(() => DataSet().ToString());
    }

    private static PostgreSqlStoredSchemaDataSetWithInsertedRows DataSet()
    {
        return new PostgreSqlStoredSchemaDataSetWithInsertedRows(
            new FakeStoredSchemaDataSet(
                new Schema(new String("Test"), [], []),
                new NpgsqlConnection(),
                _ => []
            ),
            []
        );
    }
}
