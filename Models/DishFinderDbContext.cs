using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using DishFinder.Data;

namespace DishFinder.Models
{
    public class DishFinderDbContext : IdentityDbContext<ApplicationUser>
    {
        //public DbSet<DishFinder.Models.OrderItem> OrderItem { get; set; } = default!;
        public DishFinderDbContext(DbContextOptions<DishFinderDbContext> options) : base(options) { }
        public DbSet<Stall> Stalls { get; set; }
        public DbSet<MenuItem> MenuItems { get; set; }

        public DbSet<Order> Orders { get; set; }

        public DbSet<OrderItem> OrderItems { get; set; }

        public DbSet<Review> Reviews { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<MenuItem>().Property(m => m.Price).HasPrecision(18, 2);

            //sample data
            modelBuilder.Entity<Stall>().HasData(
                new Stall { Id = 1, Name = "Taste of Lagoon", Description = "Filipino Breakfast Favorites!", Location = "Stall #1", Cuisine = "Filipino" },
                new Stall { Id = 2, Name = "Unang Kagat Tinapay Agad", Description = "Tasty Burgers and Sandwiches", Location = "Stall #2", Cuisine = "Burgers & Sandwiches" }
                );

            modelBuilder.Entity<MenuItem>().HasData(
                new MenuItem { Id = 1, Name = "Giant Burger", Price = 40, Description = "Big ahh Burger", StallId = 2 },
                new MenuItem { Id = 2, Name = "Tosilog", Price = 50, Description = "A classic Filipino especialty", StallId = 1 }
                );

            modelBuilder.Entity<Review>().HasData(
                new Review { Id = 1, MenuItemId = 2, Rating = 5, Comment = "Crispy tocino and garlic rice!", CreatedAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Review { Id = 2, MenuItemId = 2, Rating = 4, Comment = "Solid breakfast combo.", CreatedAt = new DateTime(2026, 12, 1, 1, 0, 0, DateTimeKind.Utc) }
                );
        }
    }
}
