using GestionPedidos.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GestionPedidos.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<ItemPedido> ItemsPedido => Set<ItemPedido>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Pedido>(entity =>
        {
            entity.ToTable("PEDIDOS");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .HasColumnName("ID")
                .ValueGeneratedNever();

            entity.Property(e => e.Cliente)
                .HasColumnName("CLIENTE")
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(e => e.FechaCreacion)
                .HasColumnName("FECHA_CREACION")
                .IsRequired();

            entity.Property(e => e.Estado)
                .HasColumnName("ESTADO")
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            entity.Property(e => e.Total)
                .HasColumnName("TOTAL")
                .HasPrecision(18, 2)
                .IsRequired();

            entity.HasMany(e => e.Items)
                .WithOne()
                .HasForeignKey(i => i.PedidoId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Navigation(e => e.Items)
                .UsePropertyAccessMode(PropertyAccessMode.Field);

            entity.HasIndex(e => e.FechaCreacion)
                .HasDatabaseName("IDX_PEDIDOS_FECHA");
        });

        modelBuilder.Entity<ItemPedido>(entity =>
        {
            entity.ToTable("ITEMS_PEDIDO");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .HasColumnName("ID")
                .ValueGeneratedNever();

            entity.Property(e => e.PedidoId)
                .HasColumnName("PEDIDO_ID")
                .IsRequired();

            entity.Property(e => e.Producto)
                .HasColumnName("PRODUCTO")
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(e => e.Cantidad)
                .HasColumnName("CANTIDAD")
                .IsRequired();

            entity.Property(e => e.PrecioUnitario)
                .HasColumnName("PRECIO_UNITARIO")
                .HasPrecision(18, 2)
                .IsRequired();

            entity.Ignore(e => e.Subtotal);
        });
    }
}
