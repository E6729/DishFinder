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

        public DbSet<Cuisine> Cuisines { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Stall>().Property(s => s.IsActive).HasDefaultValue(true);
            modelBuilder.Entity<Stall>()
                .HasIndex(s => s.StallNumber)
                .IsUnique()
                .HasFilter("[StallNumber] IS NOT NULL AND [IsActive] = 1");
            modelBuilder.Entity<MenuItem>().Property(m => m.Price).HasPrecision(18, 2);
            modelBuilder.Entity<OrderItem>().Property(oi => oi.UnitPrice).HasPrecision(18, 2);

            modelBuilder.Entity<Order>()
                .HasOne(o => o.Stall)
                .WithMany()
                .HasForeignKey(o => o.StallId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<OrderItem>()
                .HasOne(oi => oi.MenuItem)
                .WithMany()
                .HasForeignKey(oi => oi.MenuItemId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Cuisine>().HasData(
                new Cuisine { Id = 1, Name = "Ulam" },
                new Cuisine { Id = 2, Name = "Rice Meals" },
                new Cuisine { Id = 3, Name = "Silog" },
                new Cuisine { Id = 4, Name = "Noodles & Pasta" },
                new Cuisine { Id = 5, Name = "Burgers & Sandwiches" },
                new Cuisine { Id = 6, Name = "Fried Snacks" },
                new Cuisine { Id = 7, Name = "Street Food" },
                new Cuisine { Id = 8, Name = "Appetizers" },
                new Cuisine { Id = 9, Name = "Desserts" },
                new Cuisine { Id = 10, Name = "Bakery" },
                new Cuisine { Id = 11, Name = "Coffee" },
                new Cuisine { Id = 12, Name = "Drinks" },
                new Cuisine { Id = 13, Name = "Salads" }
                );

            //sample data
            modelBuilder.Entity<Stall>().HasData(
                new Stall { Id = 1, Name = "Taste of Lagoon", Description = "Filipino Breakfast Favorites!", StallNumber = "1", Location = StallLocation.NearLagoonEntrance, CuisineId = 3 },
                new Stall { Id = 2, Name = "Unang Kagat Tinapay Agad", Description = "Tasty Burgers and Sandwiches", StallNumber = null, Location = StallLocation.NearMainBldg, CuisineId = 5 }
                );

            modelBuilder.Entity<MenuItem>().HasData(
                new MenuItem { Id = 1, Name = "Giant Burger", Price = 40, Description = "Big ahh Burger", StallId = 2 },
                new MenuItem { Id = 2, Name = "Tosilog", Price = 50, Description = "A classic Filipino especialty", StallId = 1 }
                );

            modelBuilder.Entity<Review>().HasData(
                new Review { Id = 1, MenuItemId = 2, Rating = 5, Comment = "yummy", CreatedAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Review { Id = 2, MenuItemId = 2, Rating = 4, Comment = "solid alumsal", CreatedAt = new DateTime(2026, 12, 1, 1, 0, 0, DateTimeKind.Utc) }
                );
        }
    }
}
