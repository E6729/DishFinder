using DishFinder.Models;
using DishFinder.Services;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace DishFinder.Tests;

[TestFixture]
public class StallServiceTests
{
    private DishFinderDbContext _context = null!;
    private StallService _service = null!;

    [SetUp]
    public void SetUp()
    {
        var options = new DbContextOptionsBuilder<DishFinderDbContext>()
            .UseInMemoryDatabase(databaseName: $"DishFinderTests_{Guid.NewGuid():N}")
            .Options;

        _context = new DishFinderDbContext(options);
        _context.Cuisines.AddRange(
            new Cuisine { Id = 1, Name = "Silog" },
            new Cuisine { Id = 2, Name = "Burgers & Sandwiches" },
            new Cuisine { Id = 3, Name = "Coffee" });

        _context.Stalls.AddRange(
            new Stall
            {
                Id = 1,
                Name = "Taste of Lagoon",
                CuisineId = 1,
                Location = StallLocation.NearLagoonEntrance,
                IsActive = true,
                MenuItems = new List<MenuItem>
                {
                    new() { Id = 1, Name = "Tosilog", Price = 50m, IsAvailable = true, StallId = 1 }
                }
            },
            new Stall
            {
                Id = 2,
                Name = "Burger Hub",
                CuisineId = 2,
                Location = StallLocation.NearMainBldg,
                IsActive = true,
                MenuItems = new List<MenuItem>
                {
                    new() { Id = 2, Name = "Classic Burger", Price = 80m, IsAvailable = true, StallId = 2 }
                }
            },
            new Stall
            {
                Id = 3,
                Name = "Closed Stall",
                CuisineId = 1,
                Location = StallLocation.NearLagoonEntrance,
                IsActive = false
            });

        _context.SaveChanges();

        // GetStallsIndexAsync does not touch UserManager or IWebHostEnvironment
        _service = new StallService(_context, null!, null!);
    }

    [TearDown]
    public void TearDown()
    {
        _context.Dispose();
    }

    [Test]
    public async Task GetStallsIndexAsync_NoFilter_ReturnsAllActiveStalls()
    {
        // Arrange
        var filter = new StallFilterRequest(null, null, null, null, null, null);

        // Act
        var result = await _service.GetStallsIndexAsync(filter, null, isAdmin: false, isVendor: false);

        // Assert
        Assert.That(result.ViewModel.Stalls.Select(s => s.Name), Is.EquivalentTo(new[] { "Taste of Lagoon", "Burger Hub" }));
    }

    [Test]
    public async Task GetStallsIndexAsync_CuisineFilter_ReturnsOnlyMatchingStalls()
    {
        // Arrange
        var filter = new StallFilterRequest(null, null, null, new List<int> { 2 }, null, null);

        // Act
        var result = await _service.GetStallsIndexAsync(filter, null, isAdmin: false, isVendor: false);

        // Assert
        Assert.That(result.ViewModel.Stalls, Has.Count.EqualTo(1));
        Assert.That(result.ViewModel.Stalls[0].Name, Is.EqualTo("Burger Hub"));
    }

    [Test]
    public async Task GetStallsIndexAsync_NoMatchingResults_ReturnsEmptyList()
    {
        // Arrange
        var filter = new StallFilterRequest(null, null, null, new List<int> { 3 }, null, null);

        // Act
        var result = await _service.GetStallsIndexAsync(filter, null, isAdmin: false, isVendor: false);

        // Assert
        Assert.That(result.ViewModel.Stalls, Is.Empty);
    }

    [Test]
    public async Task GetStallsIndexAsync_NegativeMinPrice_ClampsToZero()
    {
        // Arrange
        var filter = new StallFilterRequest(null, null, null, null, MinPrice: -50m, MaxPrice: null);

        // Act
        var result = await _service.GetStallsIndexAsync(filter, null, isAdmin: false, isVendor: false);

        // Assert
        Assert.That(result.ViewModel.MinPrice, Is.EqualTo(0m));
        Assert.That(result.ViewModel.Stalls, Has.Count.EqualTo(2));
    }
}
