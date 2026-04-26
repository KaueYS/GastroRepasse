using Microsoft.EntityFrameworkCore;
using GastroRepasse.Models;

namespace GastroRepasse.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<ProcedimentoClinica> ProcedimentosClinica => Set<ProcedimentoClinica>();
    public DbSet<Pagamento> Pagamentos => Set<Pagamento>();
    public DbSet<ArquivoImportado> ArquivosImportados => Set<ArquivoImportado>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProcedimentoClinica>(e =>
        {
            e.HasIndex(p => p.AgendamentoId).IsUnique();
        });

        modelBuilder.Entity<Pagamento>(e =>
        {
            e.Property(p => p.Honorario).HasColumnType("decimal(18,2)");
            e.Property(p => p.Glosa).HasColumnType("decimal(18,2)");
            e.Property(p => p.Total).HasColumnType("decimal(18,2)");
            e.Property(p => p.ValorInformado).HasColumnType("decimal(18,2)");
            e.HasOne(p => p.ProcedimentoClinica)
             .WithMany(c => c.Pagamentos)
             .HasForeignKey(p => p.ProcedimentoClinicaId)
             .IsRequired(false);
        });

        modelBuilder.Entity<ArquivoImportado>(e =>
        {
            e.HasIndex(a => a.NomeArquivo);
        });
    }
}
