using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace Saual.Data;
internal sealed class Database : IDisposable
{
    readonly DbConnection connection;
    readonly DbTransaction transaction;
    public bool Postgres { get; }
    public Database(string path,bool write=false)
    {
        Postgres=path.StartsWith("postgresql://",StringComparison.OrdinalIgnoreCase)||path.StartsWith("postgres://",StringComparison.OrdinalIgnoreCase);
        if(Postgres)
        {
            var uri=new Uri(path);var user=uri.UserInfo.Split(':',2);
            var cfg=new NpgsqlConnectionStringBuilder {
                Host=uri.Host,Port=uri.Port<0?5432:uri.Port,Database=Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
                Username=Uri.UnescapeDataString(user[0]),Password=user.Length>1?Uri.UnescapeDataString(user[1]):"",
                SslMode=SslMode.Prefer,Timeout=15,MaxPoolSize=15
            };
            connection=new NpgsqlConnection(cfg.ConnectionString);
            connection.Open();transaction=connection.BeginTransaction(IsolationLevel.ReadCommitted);
            if(write)Run("SELECT pg_advisory_xact_lock(721349812)");
        }
        else
        {
            var sqlite=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=path,ForeignKeys=true}.ToString());
            connection=sqlite;connection.Open();transaction=sqlite.BeginTransaction(deferred:!write);
        }
    }
    DbCommand Command(string sql,object?[] values)
    {
        var cmd=connection.CreateCommand();cmd.Transaction=transaction;cmd.CommandText=sql;
        for(int i=0;i<values.Length;i++)
        {
            var p=cmd.CreateParameter();p.ParameterName="p"+i;
            object? v=values[i];
            if(v is DateTime d)v=d.ToString("yyyy-MM-dd HH:mm:ss.fffffff",CultureInfo.InvariantCulture);
            if(v==null)p.DbType=DbType.String;
            p.Value=v??DBNull.Value;cmd.Parameters.Add(p);
        }
        return cmd;
    }
    public void Run(string sql,params object?[] values){using var cmd=Command(sql,values);cmd.ExecuteNonQuery();}
    public List<T> Read<T>(string sql,Func<DbDataReader,T> map,params object?[] values)
    {
        using var cmd=Command(sql,values);using var rows=cmd.ExecuteReader();var result=new List<T>();
        while(rows.Read())result.Add(map(rows));return result;
    }
    public static DateTime Date(DbDataReader r,int i)=>r.GetValue(i) is DateTime d?d:DateTime.Parse(r.GetValue(i).ToString()!,CultureInfo.InvariantCulture);
    public static int Int(DbDataReader r,int i)=>Convert.ToInt32(r.GetValue(i),CultureInfo.InvariantCulture);
    public void Commit()=>transaction.Commit();
    public void Dispose(){transaction.Dispose();connection.Dispose();}
    public const string Schema = """
        CREATE TABLE IF NOT EXISTS Surveys(
          Id TEXT PRIMARY KEY, Title TEXT NOT NULL, Description TEXT NOT NULL, Theme TEXT NOT NULL,
          State INTEGER NOT NULL CHECK (State BETWEEN 0 AND 2), Revision INTEGER NOT NULL,
          Sample INTEGER NOT NULL, Created TEXT NOT NULL, Owner TEXT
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
          Token TEXT NOT NULL, Sent TEXT NOT NULL, Respondent TEXT, PRIMARY KEY(Survey,Token)
        );
        CREATE TABLE IF NOT EXISTS Answers(
          Survey TEXT NOT NULL, Token TEXT NOT NULL, QNo INTEGER NOT NULL, CNo INTEGER, Body TEXT,
          CHECK ((CNo IS NULL) != (Body IS NULL)),
          FOREIGN KEY(Survey,Token) REFERENCES Submissions ON DELETE CASCADE,
          FOREIGN KEY(Survey,QNo) REFERENCES Questions ON DELETE CASCADE,
          FOREIGN KEY(Survey,QNo,CNo) REFERENCES Choices ON DELETE CASCADE,
          UNIQUE(Survey,Token,QNo,CNo)
        );
        CREATE TABLE IF NOT EXISTS Accounts(
          Id TEXT PRIMARY KEY, Login TEXT NOT NULL UNIQUE, DisplayName TEXT NOT NULL, PasswordHash TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS AppMeta(KeyName TEXT PRIMARY KEY, Value TEXT NOT NULL);
        CREATE INDEX IF NOT EXISTS ix_survey_sent ON Submissions(Survey,Sent);
        CREATE INDEX IF NOT EXISTS ix_answers_q ON Answers(Survey,QNo,CNo);
        """;
}
