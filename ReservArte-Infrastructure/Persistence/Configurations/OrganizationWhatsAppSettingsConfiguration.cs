using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReservArte.Domain.Entities;

namespace ReservArte.Infrastructure.Persistence.Configurations;

public class OrganizationWhatsAppSettingsConfiguration : IEntityTypeConfiguration<OrganizationWhatsAppSettings>
{
    public void Configure(EntityTypeBuilder<OrganizationWhatsAppSettings> builder)
    {
        builder.ToTable("OrganizationWhatsAppSettings", t =>
            t.HasCheckConstraint(
                "CK_OrganizationWhatsAppSettings_Provider",
                CatalogCheck.In(nameof(OrganizationWhatsAppSettings.Provider), WhatsAppProviders.All)));

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Provider)
               .HasMaxLength(20)
               .HasDefaultValue(WhatsAppProviders.None)
               .IsRequired();
        builder.Property(s => s.WahaSession).HasMaxLength(OrganizationWhatsAppSettings.WahaSessionMaxLength);
        builder.Property(s => s.MetaPhoneNumberId).HasMaxLength(OrganizationWhatsAppSettings.MetaPhoneNumberIdMaxLength);
        builder.Property(s => s.MetaAccessTokenProtected).HasMaxLength(OrganizationWhatsAppSettings.MetaAccessTokenProtectedMaxLength);

        // Una fila por centro.
        builder.HasIndex(s => s.OrganizationId).IsUnique();

        builder.HasOne(s => s.Organization)
               .WithMany()
               .HasForeignKey(s => s.OrganizationId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}
