using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Motobuddy.Services.Database;

namespace Motobuddy.WebAPI;

public sealed class SqlServerDesignTimeFactory : IDesignTimeDbContextFactory<MotobuddyDbContext>
{
    public MotobuddyDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Motobuddy")
            ?? "Server=localhost;Database=IB220319;Integrated Security=True";
        var options = new DbContextOptionsBuilder<MotobuddyDbContext>()
            .UseSqlServer(connection)
            .Options;
        return new(options);
    }
}
