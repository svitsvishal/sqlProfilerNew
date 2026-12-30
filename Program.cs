//using MySqlProfiler.Services;
using SQLPRofiler.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<SqlProfilerService>();

var app = builder.Build();

// Clean up SQL Server session on graceful shutdown
var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
lifetime.ApplicationStopping.Register(() =>
{
    var profiler = app.Services.GetRequiredService<SqlProfilerService>();
    profiler.Stop();
});

app.UseStaticFiles();
app.UseRouting();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Profiler}/{action=Index}/{id?}");

app.Run();