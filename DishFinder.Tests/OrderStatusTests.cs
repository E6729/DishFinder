using DishFinder.Models;
using NUnit.Framework;

namespace DishFinder.Tests;

[TestFixture]
public class OrderStatusTests
{
    [Test]
    public void CanTransition_PendingToPreparing_ReturnsTrue()
    {
        // Arrange
        var current = OrderStatus.Pending;
        var next = OrderStatus.Preparing;

        // Act
        var result = OrderStatus.CanTransition(current, next);

        // Assert
        Assert.That(result, Is.True);
    }

    [Test]
    public void CanTransition_CompletedToPending_ReturnsFalse()
    {
        // Arrange
        var current = OrderStatus.Completed;
        var next = OrderStatus.Pending;

        // Act
        var result = OrderStatus.CanTransition(current, next);

        // Assert
        Assert.That(result, Is.False);
    }

    [Test]
    public void CanTransition_NullOrEmptyStatus_ReturnsFalse()
    {
        // Arrange
        string? nullStatus = null;
        var emptyStatus = "";

        // Act
        var nullNext = OrderStatus.CanTransition(OrderStatus.Pending, nullStatus);
        var emptyNext = OrderStatus.CanTransition(OrderStatus.Pending, emptyStatus);
        var nullCurrent = OrderStatus.CanTransition(nullStatus, OrderStatus.Preparing);

        // Assert
        Assert.That(nullNext, Is.False);
        Assert.That(emptyNext, Is.False);
        Assert.That(nullCurrent, Is.False);
    }
}
