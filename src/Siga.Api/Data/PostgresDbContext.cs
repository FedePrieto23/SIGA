using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Siga.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Siga.Web.Models;

namespace Siga.Web.Data;

public class PostgresDbContext(DbContextOptions<PostgresDbContext> options)
    : ApplicationDbContext(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public static void Configurar(DbContextOptionsBuilder options, string conexion) =>
        options.UseNpgsql(conexion, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory", "siga"));

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.HasDefaultSchema("siga");
        // PostgreSQL conserva el instante en UTC. La fecha operativa se calcula en Uruguay.
        var utc = new ValueConverter<DateTimeOffset, DateTimeOffset>(valor => valor.ToUniversalTime(), valor => valor);
        model.Entity<Evento>().Property(e => e.FechaOcurrencia).HasConversion(utc);
        model.Entity<Fotografia>().Property(f => f.FechaCaptura).HasConversion(utc);
    }
}

public class PostgresFactory(IDbContextFactory<PostgresDbContext> factory) : IDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext() => factory.CreateDbContext();

    public async Task<ApplicationDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
        await factory.CreateDbContextAsync(cancellationToken);
}

// EF puede generar migraciones sin abrir una conexión real ni leer la base SQLite.
public class PostgresDesignFactory : IDesignTimeDbContextFactory<PostgresDbContext>
{
    public PostgresDbContext CreateDbContext(string[] args)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSigaBackend("siga.db", "Host=localhost;Database=siga_migraciones");
        return services.BuildServiceProvider().GetRequiredService<IDbContextFactory<PostgresDbContext>>().CreateDbContext();
    }
}
