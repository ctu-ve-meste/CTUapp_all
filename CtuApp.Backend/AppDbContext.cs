using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace CtuApp.Backend.Models;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Akce> Akce { get; set; }
    public DbSet<DeviceToken> DeviceTokens { get; set; }
    public DbSet<Book> Books { get; set; }
    public DbSet<Author> Authors { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Explicitní názvy tabulek (Postgres preferuje malá písmena nebo přesné názvy)
        modelBuilder.Entity<Book>().ToTable("books");
        modelBuilder.Entity<Author>().ToTable("authors");

        // Unikátní index pro ISBN - zásadní pro tvůj "upsert" (update nebo insert)
        modelBuilder.Entity<Book>()
            .HasIndex(b => b.Ean)
            .IsUnique();
    }
}