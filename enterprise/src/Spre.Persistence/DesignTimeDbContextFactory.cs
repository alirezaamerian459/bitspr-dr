using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Spre.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<EnterpriseDbContext>
{
    public EnterpriseDbContext CreateDbContext(string[] args) => new(
        new DbContextOptionsBuilder<EnterpriseDbContext>()
            .UseSqlite("Data Source=spre-design.db").Options);
}
