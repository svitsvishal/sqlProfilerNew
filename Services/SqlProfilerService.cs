using Microsoft.Data.SqlClient;
using Microsoft.SqlServer.XEvent.XELite;
using SQLPRofiler.Models;
using System.Collections.Concurrent;

namespace SQLPRofiler.Services
{
    public class SqlProfilerService
    {
        private CancellationTokenSource? _cts;
        private readonly string _sessionName = "MyMvcProfiler";
        private string? _connStr;

        public bool IsRunning { get; private set; }
        private readonly ConcurrentQueue<CapturedSqlEvent> _events = new();

        public void Start(ProfilerStartRequest req)
        {
            if (IsRunning) return;

            bool useWindowsAuth = req.AuthType == "Windows";

            var builder = new SqlConnectionStringBuilder
            {
                DataSource = req.Server,
                InitialCatalog = "master",
                TrustServerCertificate = true,
                IntegratedSecurity = useWindowsAuth
            };

            if (!useWindowsAuth)
            {
                builder.UserID = req.Username;
                builder.Password = req.Password;
            }

            _connStr = builder.ConnectionString;

            string whereClause = string.IsNullOrWhiteSpace(req.Database)
                ? ""
                : $" WHERE ([sqlserver].[database_name] = N'{req.Database.Replace("'", "''")}')";

            string sql = $@"
            IF EXISTS (SELECT * FROM sys.server_event_sessions WHERE name = '{_sessionName}')
                DROP EVENT SESSION [{_sessionName}] ON SERVER;

            CREATE EVENT SESSION [{_sessionName}] ON SERVER
            ADD EVENT sqlserver.rpc_completed(
                ACTION(sqlserver.database_name, sqlserver.sql_text){whereClause}
            ),
            ADD EVENT sqlserver.sql_batch_completed(
                ACTION(sqlserver.database_name){whereClause}
            )
            WITH (MAX_DISPATCH_LATENCY=1 SECONDS);

            ALTER EVENT SESSION [{_sessionName}] ON SERVER STATE = START;";

            using (var conn = new SqlConnection(_connStr))
            {
                conn.Open();
                using var cmd = new SqlCommand(sql, conn);
                cmd.ExecuteNonQuery();
            }

            _cts = new CancellationTokenSource();
            IsRunning = true;

            Task.Run(async () =>
            {
                var streamer = new XELiveEventStreamer(_connStr, _sessionName);
                try
                {
                    await streamer.ReadEventStream(
                        () => Task.CompletedTask,
                        xEvent =>
                        {
                            var durationMs = xEvent.Fields.TryGetValue("duration", out var d)
                                ? Convert.ToInt64(d) / 1000.0 : 0;
                            var dbName = xEvent.Actions.TryGetValue("database_name", out var db)
                                ? db?.ToString() ?? "" : "";
                            var sqlText = xEvent.Fields.TryGetValue("batch_text", out var bt) ? bt?.ToString()
                                : xEvent.Fields.TryGetValue("statement", out var st) ? st?.ToString()
                                : xEvent.Actions.TryGetValue("sql_text", out var actSql) ? actSql?.ToString() : "";

                            _events.Enqueue(new CapturedSqlEvent
                            {
                                Time = DateTime.Now,
                                EventName = xEvent.Name,
                                Database = dbName,
                                DurationMs = durationMs,
                                SqlText = sqlText ?? ""
                            });

                            while (_events.Count > 100)
                                _events.TryDequeue(out _);

                            return Task.CompletedTask;
                        },
                        _cts.Token
                    );
                }
                catch
                {
                    // Ignored on cancellation
                }
                finally
                {
                    IsRunning = false;
                }
            });
        }

        public void Stop()
        {
            if (!IsRunning && string.IsNullOrEmpty(_connStr)) return;

            _cts?.Cancel();
            IsRunning = false;

            try
            {
                string sql = $@"
                IF EXISTS (SELECT * FROM sys.server_event_sessions WHERE name = '{_sessionName}')
                    DROP EVENT SESSION [{_sessionName}] ON SERVER;";

                using var conn = new SqlConnection(_connStr);
                conn.Open();
                using var cmd = new SqlCommand(sql, conn);
                cmd.ExecuteNonQuery();
            }
            catch { /* Swallow cleanup errors if server is unreachable */ }
        }

        public void Clear()
        {
            while (_events.TryDequeue(out _)) { }
        }

        public List<CapturedSqlEvent> GetLatestEvents()
        {
            return _events.Reverse().ToList();
        }
    }
}
