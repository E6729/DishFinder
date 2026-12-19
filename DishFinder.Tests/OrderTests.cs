using DishFinder.Models;
using NUnit.Framework;

namespace DishFinder.Tests;

[TestFixture]
public class OrderTests
{
    [Test]
    public void Total_MultipleOrderItems_ReturnsSumOfPriceTimesQuantity()
    {
        // Arrange
        var order = new Order
        {
            OrderItems = new List<OrderItem>
            {
                new() { ItemName = "Tosilog", UnitPrice = 50.00m, Quantity = 2 },
                new() { ItemName = "Iced Tea", UnitPrice = 25.50m, Quantity = 3 }
            }
        };

        // Act
        var total = order.Total;

        // Assert
        Assert.That(total, Is.EqualTo(176.50m));
    }

    [Test]
    public void Total_EmptyOrderItems_ReturnsZero()
    {
        // Arrange
        var order = new Order { OrderItems = new List<OrderItem>() };

        // Act
        var total = order.Total;

        // Assert
        Assert.That(total, Is.EqualTo(0m));
    }
}
