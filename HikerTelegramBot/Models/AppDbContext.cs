using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;

namespace HikerTelegramBot.Models
{
    
    public class AppDbContext : DbContext
    {
        
        public DbSet<Hiker> Hikers { get; set; }

        public DbSet<Route> Routes { get; set; }

        public DbSet<Product> Products { get; set; }
        
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlite("Data Source=bot_database.db");
        }
    }
}