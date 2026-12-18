using System.Security.Claims;
using DishFinder.Extensions;
using NUnit.Framework;

namespace DishFinder.Tests;

[TestFixture]
public class ClaimsPrincipalExtensionsTests
{
    private static ClaimsPrincipal CreateUser(string userId, params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId) };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    [Test]
    public void CanManage_AdminWithDifferentOwner_ReturnsTrue()
    {
        // Arrange
        var admin = CreateUser("admin-1", "Admin");

        // Act
        var result = admin.CanManage("vendor-99");

        // Assert
        Assert.That(result, Is.True);
    }

    [Test]
    public void CanManage_VendorMatchingOwner_ReturnsTrue()
    {
        // Arrange
        var vendor = CreateUser("vendor-1", "Vendor");

        // Act
        var result = vendor.CanManage("vendor-1");

        // Assert
        Assert.That(result, Is.True);
    }

    [Test]
    public void CanManage_VendorWrongOwner_ReturnsFalse()
    {
        // Arrange
        var vendor = CreateUser("vendor-1", "Vendor");

        // Act
        var result = vendor.CanManage("vendor-2");

        // Assert
        Assert.That(result, Is.False);
    }

    [Test]
    public void CanManage_VendorNullOwnerId_ReturnsFalse()
    {
        // Arrange
        var vendor = CreateUser("vendor-1", "Vendor");

        // Act
        var result = vendor.CanManage(null);

        // Assert
        Assert.That(result, Is.False);
    }
}
