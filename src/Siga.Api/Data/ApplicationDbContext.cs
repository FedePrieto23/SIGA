using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Siga.Web.Models;

namespace Siga.Web.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Establecimiento> Establecimientos => Set<Establecimiento>();
    public DbSet<Potrero> Potreros => Set<Potrero>();
    public DbSet<Campana> Campanas => Set<Campana>();
    public DbSet<Evento> Eventos => Set<Evento>();
    public DbSet<Fotografia> Fotografias => Set<Fotografia>();
    public DbSet<TareaAgricola> Tareas => Set<TareaAgricola>();
    public DbSet<Jornada> Jornadas => Set<Jornada>();
    public DbSet<RecursoUtilizado> Recursos => Set<RecursoUtilizado>();
    public DbSet<Evaluacion> Evaluaciones => Set<Evaluacion>();
    public DbSet<OperacionCampo> OperacionesCampo => Set<OperacionCampo>();
    public DbSet<PertenenciaEmpresa> PertenenciasEmpresa => Set<PertenenciaEmpresa>();
    public DbSet<AsignacionEstablecimiento> AsignacionesEstablecimiento => Set<AsignacionEstablecimiento>();
    public DbSet<CambioAuditoria> CambiosAuditoria => Set<CambioAuditoria>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<OperacionCampo>().HasKey(o => new { o.UsuarioId, o.OperacionId });
        model.Entity<PertenenciaEmpresa>().HasKey(p => new { p.UsuarioId, p.EmpresaId });
        model.Entity<AsignacionEstablecimiento>().HasKey(p => new { p.UsuarioId, p.EstablecimientoId });
        model.Entity<Establecimiento>().HasIndex(e => new { e.EmpresaId, e.NombreNormalizado }).IsUnique();
        model.Entity<Potrero>().HasIndex(p => new { p.EstablecimientoId, p.NombreNormalizado }).IsUnique();
        model.Entity<Campana>().HasIndex(c => new { c.PotreroId, c.NombreNormalizado }).IsUnique();
        model.Entity<CambioAuditoria>().HasIndex(c => new { c.EmpresaId, c.FechaUtc });
        // La historia se conserva: las relaciones no deben borrar registros en cascada.
        foreach (var relation in model.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys())
                     .Where(f => f.DeclaringEntityType.ClrType.Namespace == "Siga.Web.Models"))
            relation.DeleteBehavior = DeleteBehavior.Restrict;
    }
}
