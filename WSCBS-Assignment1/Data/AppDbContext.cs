using Microsoft.EntityFrameworkCore;
using WSCBS_Assignment1.Models;

namespace WSCBS_Assignment1.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<MappingIdentity> UrlMappings { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<MappingIdentity>()
                .HasIndex(m => m.ShortCode)
                .IsUnique(); // short codes must be unique, like dictionary keys
        }
    }
}
