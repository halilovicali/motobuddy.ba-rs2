using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Motobuddy.Services.Database;
using Motobuddy.Services.Recommendations;
using Motobuddy.Worker;

var builder = Host.CreateApplicationBuilder(args);
var configuration = builder.Configuration;
var connection = new SqlConnectionStringBuilder(configuration.GetConnectionString("Motobuddy")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Motobuddy."));
if (configuration["Database:Password"] is { Length: > 0 } password)
    connection.Password = password;

builder.Services.AddDbContext<MotobuddyDbContext>(options =>
    options.UseSqlServer(connection.ConnectionString, sql => sql.EnableRetryOnFailure()));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<RecommendationJob>();
builder.Services.AddSingleton(TrainingQueue.Configure(configuration));
builder.Services.AddHostedService<TrainingConsumer>();
await builder.Build().RunAsync();
