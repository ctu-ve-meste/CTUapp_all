using Microsoft.EntityFrameworkCore;
using CtuApp.Backend.Models;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Akce> Akce { get; set; }
    public DbSet<DeviceToken> DeviceTokens { get; set; } // Tato tabulka je nutná pro FCM
}