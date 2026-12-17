using Microsoft.Data.Sqlite;

namespace Saual.Data;

// Бір операцияның барлық SQL сұрауы бір транзакцияға кіреді.
internal sealed class Database : IDisposable
{
    readonly SqliteConnection connection;
    readonly SqliteTransaction transaction;

    public Database(string path, bool write = false)
    {
        connection = new(new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true }.ToString());
        connection.Open();
        transaction = connection.BeginTransaction(deferred: !write);
    }
    private SqliteCommand Command(string sql, object?[] values)
    {
        var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = sql;
        for (int i = 0; i < values.Length; i++)
            cmd.Parameters.AddWithValue($"@p{i}", values[i] ?? DBNull.Value);
        return cmd;
    }
    public void Run(string sql, params object?[] values)
    {
        using var cmd = Command(sql, values);
        cmd.ExecuteNonQuery();
    }
    public List<T> Read<T>(string sql, Func<SqliteDataReader,T> map, params object?[] values)
    {
        using var cmd = Command(sql, values);
        using var rows = cmd.ExecuteReader();
        var result = new List<T>();
        while (rows.Read()) result.Add(map(rows));
        return result;
    }
    public void EnableTextSearch() => connection.CreateFunction<string,string,bool>(
        "contains_ci", (value, search) => value.Contains(search, StringComparison.OrdinalIgnoreCase), isDeterministic:true);

    public void Commit() => transaction.Commit();
    public void Dispose() { transaction.Dispose(); connection.Dispose(); }

    public const string Schema = """
        CREATE TABLE IF NOT EXISTS AdminAccess(
          Id INTEGER PRIMARY KEY CHECK(Id = 1), PasswordHash TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS Accounts(
          Id TEXT PRIMARY KEY, Name TEXT NOT NULL, Email TEXT NOT NULL, EmailKey TEXT NOT NULL UNIQUE,
          PasswordHash TEXT NOT NULL, Role TEXT NOT NULL CHECK(Role IN ('student','teacher'))
        );
        CREATE TABLE IF NOT EXISTS Surveys(
          Id TEXT PRIMARY KEY, Title TEXT NOT NULL, Description TEXT NOT NULL, Theme TEXT NOT NULL,
          State INTEGER NOT NULL CHECK (State BETWEEN 0 AND 2), Revision INTEGER NOT NULL,
          Sample INTEGER NOT NULL, Created TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS Questions(
          Survey TEXT NOT NULL REFERENCES Surveys(Id) ON DELETE CASCADE,
          QNo INTEGER NOT NULL, Prompt TEXT NOT NULL, Kind INTEGER NOT NULL, Required INTEGER NOT NULL,
          PRIMARY KEY(Survey,QNo)
        );
        CREATE TABLE IF NOT EXISTS Choices(
          Survey TEXT NOT NULL, QNo INTEGER NOT NULL, CNo INTEGER NOT NULL, Label TEXT NOT NULL,
          PRIMARY KEY(Survey,QNo,CNo),
          FOREIGN KEY(Survey,QNo) REFERENCES Questions ON DELETE CASCADE
        );
        CREATE TABLE IF NOT EXISTS Submissions(
          Survey TEXT NOT NULL REFERENCES Surveys(Id) ON DELETE CASCADE,
          Token TEXT NOT NULL, Sent TEXT NOT NULL, PRIMARY KEY(Survey,Token)
        );
        CREATE TABLE IF NOT EXISTS Answers(
          Survey TEXT NOT NULL, Token TEXT NOT NULL, QNo INTEGER NOT NULL, CNo INTEGER, Body TEXT,
          CHECK ((CNo IS NULL) != (Body IS NULL)),
          FOREIGN KEY(Survey,Token) REFERENCES Submissions ON DELETE CASCADE,
          FOREIGN KEY(Survey,QNo) REFERENCES Questions ON DELETE CASCADE,
          FOREIGN KEY(Survey,QNo,CNo) REFERENCES Choices ON DELETE CASCADE,
          UNIQUE(Survey,Token,QNo,CNo)
        );
        CREATE INDEX IF NOT EXISTS ix_survey_sent ON Submissions(Survey,Sent);
        CREATE INDEX IF NOT EXISTS ix_answers_q ON Answers(Survey,QNo,CNo);
        """;
}
