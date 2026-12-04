using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace ARMSGUARD.Tests.Fakes;

public sealed record ExecutedDbCommand(string CommandText, IReadOnlyDictionary<string, object?> Parameters);

public sealed class MockDbConnection : DbConnection
{
    private ConnectionState _state = ConnectionState.Closed;

    public List<ExecutedDbCommand> ExecutedCommands { get; } = [];
    public Func<string, IReadOnlyDictionary<string, object?>, DataTable>? OnQuery { get; set; }
    public Func<string, IReadOnlyDictionary<string, object?>, object?>? OnScalar { get; set; }
    public Func<string, IReadOnlyDictionary<string, object?>, int>? OnNonQuery { get; set; }
    public Exception? ExceptionToThrow { get; set; }

    [AllowNull]
    public override string ConnectionString { get; set; } = "Server=(mock);Database=ArmsGuardTest;";
    public override string Database => "ArmsGuardTest";
    public override string DataSource => "(mock)";
    public override string ServerVersion => "16.0.0";
    public override ConnectionState State => _state;

    public override void ChangeDatabase(string databaseName) { }
    public override void Close() => _state = ConnectionState.Closed;
    public override void Open() => _state = ConnectionState.Open;

    public override Task OpenAsync(CancellationToken cancellationToken)
    {
        _state = ConnectionState.Open;
        return Task.CompletedTask;
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
        throw new NotSupportedException();

    protected override DbCommand CreateDbCommand() => new MockDbCommand(this);

    internal ExecutedDbCommand RecordCommand(string sql, DbParameterCollection parameters)
    {
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (DbParameter parameter in parameters)
        {
            var key = parameter.ParameterName.TrimStart('@');
            dict[key] = parameter.Value == DBNull.Value ? null : parameter.Value;
        }

        var recorded = new ExecutedDbCommand(sql, dict);
        ExecutedCommands.Add(recorded);
        if (ExceptionToThrow is not null)
        {
            throw ExceptionToThrow;
        }

        return recorded;
    }

    public static DataTable CreateTable(params (string Name, Type Type)[] columns)
    {
        var table = new DataTable();
        foreach (var (name, type) in columns)
        {
            table.Columns.Add(name, type);
        }

        return table;
    }

    private sealed class MockDbCommand(MockDbConnection connection) : DbCommand
    {
        private readonly MockDbParameterCollection _parameters = new();

        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; } = 30;
        public override CommandType CommandType { get; set; } = CommandType.Text;
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; } = connection;
        protected override DbParameterCollection DbParameterCollection => _parameters;
        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel() { }
        public override void Prepare() { }

        public override int ExecuteNonQuery()
        {
            var cmd = connection.RecordCommand(CommandText, _parameters);
            return connection.OnNonQuery?.Invoke(cmd.CommandText, cmd.Parameters) ?? 1;
        }

        public override object? ExecuteScalar()
        {
            var cmd = connection.RecordCommand(CommandText, _parameters);
            return connection.OnScalar?.Invoke(cmd.CommandText, cmd.Parameters);
        }

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            var cmd = connection.RecordCommand(CommandText, _parameters);
            var table = connection.OnQuery?.Invoke(cmd.CommandText, cmd.Parameters) ?? new DataTable();
            return table.CreateDataReader();
        }

        protected override DbParameter CreateDbParameter() => new MockDbParameter();
    }

    private sealed class MockDbParameter : DbParameter
    {
        public override DbType DbType { get; set; }
        public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
        public override bool IsNullable { get; set; } = true;
        [AllowNull]
        public override string ParameterName { get; set; } = string.Empty;
        public override int Size { get; set; }
        [AllowNull]
        public override string SourceColumn { get; set; } = string.Empty;
        public override bool SourceColumnNullMapping { get; set; }
        public override object? Value { get; set; }
        public override void ResetDbType() { }
    }

    private sealed class MockDbParameterCollection : DbParameterCollection
    {
        private readonly List<DbParameter> _items = [];

        public override int Count => _items.Count;
        public override object SyncRoot => ((ICollection)_items).SyncRoot;

        public override int Add(object value)
        {
            _items.Add((DbParameter)value);
            return _items.Count - 1;
        }

        public override void AddRange(Array values)
        {
            foreach (var value in values)
            {
                Add(value!);
            }
        }

        public override void Clear() => _items.Clear();
        public override bool Contains(object value) => _items.Contains((DbParameter)value);
        public override bool Contains(string value) => IndexOf(value) >= 0;
        public override void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);
        public override IEnumerator GetEnumerator() => _items.GetEnumerator();
        public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
        public override int IndexOf(string parameterName) =>
            _items.FindIndex(p => string.Equals(p.ParameterName.TrimStart('@'), parameterName.TrimStart('@'), StringComparison.OrdinalIgnoreCase));
        public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
        public override void Remove(object value) => _items.Remove((DbParameter)value);
        public override void RemoveAt(int index) => _items.RemoveAt(index);
        public override void RemoveAt(string parameterName)
        {
            var idx = IndexOf(parameterName);
            if (idx >= 0) _items.RemoveAt(idx);
        }

        protected override DbParameter GetParameter(int index) => _items[index];
        protected override DbParameter GetParameter(string parameterName) => _items[IndexOf(parameterName)];
        protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
        protected override void SetParameter(string parameterName, DbParameter value) => _items[IndexOf(parameterName)] = value;
    }
}
