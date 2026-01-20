using Microsoft.EntityFrameworkCore;

namespace PVApp.NET.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<ShopToken> Tokens { get; set; }
}
