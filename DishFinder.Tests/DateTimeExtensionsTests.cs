using DishFinder.Extensions;
using NUnit.Framework;

namespace DishFinder.Tests;

[TestFixture]
public class DateTimeExtensionsTests
{
    [Test]
    public void ToManilaTime_UtcDateTimeCrossingMidnight_AddsEightHours()
    {
        // Arrange
        var utc = new DateTime(2026, 12, 18, 16, 0, 0, DateTimeKind.Utc);

        // Act
        var manila = utc.ToManilaTime();

        // Assert
        Assert.That(manila, Is.EqualTo(new DateTime(2026, 12, 19, 0, 0, 0)));
    }

    [Test]
    public void ToManilaTime_UnspecifiedKind_TreatsAsUtcAndAddsEightHours()
    {
        // Arrange
        var unspecified = new DateTime(2026, 12, 18, 2, 30, 0, DateTimeKind.Unspecified);

        // Act
        var manila = unspecified.ToManilaTime();

        // Assert
        Assert.That(manila, Is.EqualTo(new DateTime(2026, 12, 18, 10, 30, 0)));
    }
}
