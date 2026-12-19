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

            // Explicit main-category FK so it stays distinct from the SubTags many-to-many join table
            modelBuilder.Entity<Stall>()
                .HasOne(s => s.Cuisine)
                .WithMany(c => c.Stalls)
                .HasForeignKey(s => s.CuisineId);

            modelBuilder.Entity<Stall>()
                .HasMany(s => s.SubTags)
                .WithMany()
                .UsingEntity<Dictionary<string, object>>(
                    "StallSubTags",
                    j => j.HasOne<Cuisine>().WithMany().HasForeignKey("CuisineId").OnDelete(DeleteBehavior.Restrict),
                    j => j.HasOne<Stall>().WithMany().HasForeignKey("StallId").OnDelete(DeleteBehavior.Cascade),
                    j => j.HasKey("StallId", "CuisineId"));
            modelBuilder.Entity<MenuItem>().Property(m => m.Price).HasPrecision(18, 2);
            modelBuilder.Entity<OrderItem>().Property(oi => oi.UnitPrice).HasPrecision(18, 2);

            modelBuilder.Entity<Order>()
                .HasIndex(o => o.OrderCode)
                .IsUnique();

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

            // Stall-level reviews cascade on stall hard-delete; MenuItem uses Restrict to avoid SQL Server multiple cascade paths
            modelBuilder.Entity<Review>()
                .HasOne(r => r.Stall)
                .WithMany(s => s.Reviews)
                .HasForeignKey(r => r.StallId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Review>()
                .HasOne(r => r.MenuItem)
                .WithMany(m => m.Reviews)
                .HasForeignKey(r => r.MenuItemId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Review>()
                .HasIndex(r => new { r.StallId, r.UserId })
                .IsUnique()
                .HasFilter("[UserId] IS NOT NULL");

            // Preserve existing IDs 1-13 so existing Stalls.CuisineId foreign keys stay valid
            modelBuilder.Entity<Cuisine>().HasData(
                new Cuisine { Id = 1, Name = "Campus Classic" },
                new Cuisine { Id = 2, Name = "Rice Meals" },
                new Cuisine { Id = 3, Name = "Silog" },
                new Cuisine { Id = 4, Name = "Noodles" },
                new Cuisine { Id = 5, Name = "Burgers & Sandwiches" },
                new Cuisine { Id = 6, Name = "Snacks" },
                new Cuisine { Id = 7, Name = "Street Food" },
                new Cuisine { Id = 8, Name = "Dumplings & Siomai" },
                new Cuisine { Id = 9, Name = "Desserts" },
                new Cuisine { Id = 10, Name = "Waffles & Pancakes" },
                new Cuisine { Id = 11, Name = "Coffee" },
                new Cuisine { Id = 12, Name = "Beverages" },
                new Cuisine { Id = 13, Name = "Variety" },
                new Cuisine { Id = 14, Name = "Chicken" },
                new Cuisine { Id = 15, Name = "Pasta" },
                new Cuisine { Id = 16, Name = "Seafood" },
                new Cuisine { Id = 17, Name = "Milk Tea" }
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
                new Review { Id = 1, StallId = 1, MenuItemId = 2, Rating = 5, Comment = "yummy", CreatedAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Review { Id = 2, StallId = 1, MenuItemId = 2, Rating = 4, Comment = "solid alumsal", CreatedAt = new DateTime(2026, 12, 1, 1, 0, 0, DateTimeKind.Utc) }
                );
        }
    }
}
