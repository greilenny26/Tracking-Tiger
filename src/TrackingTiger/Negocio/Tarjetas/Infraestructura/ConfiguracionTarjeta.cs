using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Tracking_Tiger.Negocio.Tarjetas.Dominio;

namespace Tracking_Tiger.Negocio.Tarjetas.Infraestructura;

// Mapeo de Tarjeta. El Core lo aplica con ApplyConfigurationsFromAssembly sin nombrarlo (RD-03).
public sealed class ConfiguracionTarjeta : IEntityTypeConfiguration<Tarjeta>
{
    public void Configure(EntityTypeBuilder<Tarjeta> tarjeta)
    {
        tarjeta.ToTable("Tarjetas");
        tarjeta.HasKey(t => t.Id);
        tarjeta.Property(t => t.Titular).IsRequired().HasMaxLength(100);
        tarjeta.Property(t => t.UltimosCuatro).IsRequired().HasMaxLength(4);
        tarjeta.Property(t => t.LimiteCredito).IsRequired().HasPrecision(18, 2);
        // H-02: el consumo y el estado son tokens de concurrencia. Si otra transacción los cambió desde que se
        // leyó la tarjeta, el guardado falla y ServicioTarjetas repite la operación con los datos nuevos.
        tarjeta.Property(t => t.Consumido).IsRequired().HasPrecision(18, 2).IsConcurrencyToken();
        // RF-NEG-03: el estado se guarda como texto, legible en DB Browser.
        tarjeta.Property(t => t.Estado).IsRequired().HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        tarjeta.Property(t => t.FechaEmision).IsRequired();
        tarjeta.Ignore(t => t.Disponible);
        tarjeta.Ignore(t => t.NumeroEnmascarado);
    }
}
