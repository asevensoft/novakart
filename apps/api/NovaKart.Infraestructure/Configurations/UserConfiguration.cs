using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaKart.Domain.Entities;

namespace NovaKart.Infraestructure.Configurations
{
    public class UserConfiguration : IEntityTypeConfiguration<User>
    {
        public void Configure(EntityTypeBuilder<User> builder)
        {
            builder.HasKey(u => u.Id);

            builder.Property(u => u.Username)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(u => u.Email)
                .IsRequired()
                .HasMaxLength(256);

            builder.Property(u => u.PasswordHash)
                .IsRequired();

            builder.Property(u => u.Phone)
                .HasMaxLength(20);

            builder.ToTable(table => table.HasCheckConstraint("CK_Users_Role", "\"Role\" IN (0, 1)"));

            builder.HasIndex(u => u.Username).IsUnique();
        }
    }
}
