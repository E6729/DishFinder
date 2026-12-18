using DishFinder.ViewModels;

namespace DishFinder.Services;

public interface IAdminService
{
    Task<AdminPanelViewModel> GetAdminPanelAsync(string? tab);
    Task<AdminResetResult> ResetDatabaseAsync(string adminUserId, string? confirmationPhrase, string? password);
}

public sealed record AdminResetResult(
    bool Succeeded,
    string Message);
