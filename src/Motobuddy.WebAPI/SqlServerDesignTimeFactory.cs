using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Motobuddy.Services.Database;

namespace Motobuddy.WebAPI;

public sealed class SqlServerDesignTimeFactory : IDesignTimeDbContextFactory<MotobuddyDbContext>
{
    public MotobuddyDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Motobuddy")
            ?? Environment.GetEnvironmentVariable("MOTOBUDDY_SQL_CONNECTION_STRING")
            ?? throw new InvalidOperationException("Set the SQL Server connection string for EF design-time commands.");
        var options = new DbContextOptionsBuilder<MotobuddyDbContext>()
            .UseSqlServer(connection)
            .Options;
        return new(options);
    }
}
