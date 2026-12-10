using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadNa.Web.Data.Entities;

namespace RoadNa.Web.Data.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        // Table and column names follow DataBase/database-data.js (snake_case).
        b.ToTable("category");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(80).IsRequired();
        b.Property(x => x.Keywords).HasColumnName("keywords").HasMaxLength(400);
        b.HasIndex(x => x.Name).IsUnique().HasDatabaseName("UQ_category_name");
    }
}
