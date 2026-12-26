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
    public DbSet<DeviceCredential> DeviceCredentials { get; set; }
    public DbSet<Filter> Filters { get; set; }
    public DbSet<ReadingDay> ReadingDays { get; set; }
    public DbSet<TransferCode> TransferCodes { get; set; }
    public DbSet<TransferClaim> TransferClaims { get; set; }
    public DbSet<DatingSkip> DatingSkips { get; set; }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        // Povolení Postgres extenze pro textové vyhledávání
        modelBuilder.HasPostgresExtension("pg_trgm");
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
        modelBuilder.Entity<Akce>().HasIndex(a => a.Slug).IsUnique().HasFilter("\"Slug\" IS NOT NULL");
        modelBuilder.Entity<TransferCode>().ToTable("transfer_codes");
        modelBuilder.Entity<TransferCode>().HasIndex(c => c.CodeHash).IsUnique();
        // Jedna identita = nejvýše jeden kód; vypršené kódy uklízí worker (index na ExpiresAt).
        modelBuilder.Entity<TransferCode>().HasIndex(c => c.DeviceId).IsUnique();
        modelBuilder.Entity<TransferCode>().HasIndex(c => c.ExpiresAt);
        modelBuilder.Entity<TransferCode>()
            .HasOne<DeviceCredential>().WithMany().HasPrincipalKey(d => d.DeviceId).HasForeignKey(c => c.DeviceId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<TransferClaim>().ToTable("transfer_claims");
        modelBuilder.Entity<TransferClaim>().HasIndex(c => c.CodeHash).IsUnique();
        modelBuilder.Entity<TransferClaim>().HasIndex(c => c.DeviceId).IsUnique();
        modelBuilder.Entity<TransferClaim>().HasIndex(c => c.ExpiresAt);
        modelBuilder.Entity<TransferClaim>()
            .HasOne<DeviceCredential>().WithMany().HasPrincipalKey(d => d.DeviceId).HasForeignKey(c => c.DeviceId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<DatingSkip>().ToTable("dating_skips");
        modelBuilder.Entity<DatingSkip>().HasIndex(d => new { d.DeviceId, d.BookId }).IsUnique();
        modelBuilder.Entity<ReadingDay>().ToTable("reading_days");
        modelBuilder.Entity<ReadingDay>().HasIndex(r => new { r.DeviceId, r.Day }).IsUnique();
        // GIN index na název knihy
        modelBuilder.Entity<Book>()
            .HasIndex(b => b.Title)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");
        // GIN index pro vyhledávání v názvu série
        modelBuilder.Entity<Book>()
            .HasIndex(b => b.Series)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");

        // GIN index pro vyhledávání ve jméně autora
        modelBuilder.Entity<Author>()
            .HasIndex(a => a.Name)
            .HasMethod("gin")
            .HasOperators("gin_trgm_ops");

        // PŘIDEJ TENTO NOVÝ pro unikátnost:
        modelBuilder.Entity<Author>()
            .HasIndex(a => a.Name, "IX_authors_Name_Unique")
            .IsUnique();

        modelBuilder.Entity<DeviceCredential>()
            .Property(d => d.DeviceId)
            .HasMaxLength(50);
        modelBuilder.Entity<DeviceCredential>()
            .HasIndex(d => d.DeviceId)
            .IsUnique();
    }
}