using Microsoft.EntityFrameworkCore;

namespace CtuApp.Backend.Models;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Akce> Akce { get; set; }
    public DbSet<DeviceToken> DeviceTokens { get; set; }
    public DbSet<Book> Books { get; set; }
    public DbSet<Author> Authors { get; set; }
    public DbSet<User_Book> user_books { get; set; }
    public DbSet<BookAuthor> BookAuthors { get; set; }
    public DbSet<ReportedBook> ReportedBooks { get; set; }
    public DbSet<UserStreak> UserStreaks { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Explicitní názvy tabulek (Postgres preferuje malá písmena nebo přesné názvy)
        modelBuilder.Entity<Book>().ToTable("books");
        modelBuilder.Entity<Author>().ToTable("authors");
        modelBuilder.Entity<User_Book>().ToTable("user_books");
        modelBuilder.Entity<UserStreak>().ToTable("user_streaks");
        // Unikátní index pro ISBN - zásadní pro tvůj "upsert" (update nebo insert)
        modelBuilder.Entity<Book>()
            .HasIndex(b => b.Ean)
            .IsUnique();
        modelBuilder.Entity<BookAuthor>()
        .HasKey(ba => new { ba.BookId, ba.AuthorId });

        modelBuilder.Entity<BookAuthor>()
            .HasOne(ba => ba.Book)
            .WithMany(b => b.BookAuthors)
            .HasForeignKey(ba => ba.BookId);

        modelBuilder.Entity<BookAuthor>()
            .HasOne(ba => ba.Author)
            .WithMany(a => a.BookAuthors)
            .HasForeignKey(ba => ba.AuthorId);
        modelBuilder.Entity<User_Book>()
        .Property(u => u.Status)
        .HasConversion<string>();
        modelBuilder.Entity<DeviceToken>().HasIndex(d => d.DeviceId);
        modelBuilder.Entity<User_Book>().HasIndex(u => u.DeviceId);
        modelBuilder.Entity<UserStreak>().HasIndex(s => s.DeviceId);
    }
}