using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace Pure.RelationalSchema.Storage.PostgreSQL.Insertion.Tests.Fakes;

/// <summary>
/// A <see cref="DbConnection"/> over another one that remembers every command it
/// creates. It does not own the wrapped connection, so it does not dispose it.
/// </summary>
internal sealed class ConnectionWithTrackedCommands(DbConnection connection)
    : DbConnection
{
    private readonly List<DbCommand> _commands = [];

    public IReadOnlyList<DbCommand> Commands => _commands;

    [AllowNull]
    public override string ConnectionString
    {
        get => connection.ConnectionString;
        set => connection.ConnectionString = value;
    }

    public override string Database => connection.Database;

    public override string DataSource => connection.DataSource;

    public override string ServerVersion => connection.ServerVersion;

    public override ConnectionState State => connection.State;

    public override void ChangeDatabase(string databaseName)
    {
        connection.ChangeDatabase(databaseName);
    }

    public override void Close()
    {
        connection.Close();
    }

    public override void Open()
    {
        connection.Open();
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        return connection.BeginTransaction(isolationLevel);
    }

    protected override DbCommand CreateDbCommand()
    {
        DbCommand command = connection.CreateCommand();
        _commands.Add(command);
        return command;
    }
}
