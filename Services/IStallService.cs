using DishFinder.Models;
using DishFinder.ViewModels;

namespace DishFinder.Services;

/// <summary>
/// Encapsulates stall browsing/filtering, form options, validation, CRUD, and soft-delete logic.
/// </summary>
public interface IStallService
{
    Task<StallIndexResult> GetStallsIndexAsync(StallFilterRequest filter, string? userId, bool isAdmin, bool isVendor);
    Task<ManageStallsViewModel> GetManagedStallsAsync(string userId);
    Task<StallDashboardLoadResult> GetStallDashboardAsync(int id, string? tab, string? userId, bool isAdmin, bool isVendor);
    Task<StallAccessResult> GetStallDetailsAsync(int id, string? userId, bool isAdmin, bool isVendor);
    Task PopulateFormOptionsAsync(StallFormViewModel model, bool isAdmin);
    Task<StallMutationResult> CreateStallAsync(StallFormViewModel model, bool baseModelStateValid);
    Task<StallEditLoadResult> GetStallForEditAsync(int id, string? userId, bool isAdmin, bool isVendor);
    Task<StallMutationResult> UpdateStallAsync(int id, StallFormViewModel model, string? userId, bool isAdmin, bool isVendor, bool baseModelStateValid);
    Task<StallAccessResult> GetStallForDeleteAsync(int id, string? userId, bool isAdmin, bool isVendor);
    Task<StallDeleteResult> DeleteStallAsync(int id, string? userId, bool isAdmin, bool isVendor);
}

public sealed record StallFilterRequest(
    string? SearchQuery,
    string? SortBy,
    string? Location,
    List<int>? SelectedCuisines,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? PriceSort = null);

public sealed record StallIndexResult(
    StallIndexViewModel ViewModel,
    bool VendorHasNoStall);

public enum StallAccessStatus
{
    Found,
    NotFound,
    Forbidden
}

public sealed record StallAccessResult(
    StallAccessStatus Status,
    Stall? Stall = null);

public sealed record StallEditLoadResult(
    StallAccessStatus Status,
    StallFormViewModel? Model = null);

public sealed record StallDashboardLoadResult(
    StallAccessStatus Status,
    StallDashboardViewModel? Model = null);

public enum StallMutationOutcome
{
    Succeeded,
    NotFound,
    Forbidden,
    ValidationFailed
}

public sealed record StallValidationError(string Field, string Message);

public sealed record StallMutationResult(
    StallMutationOutcome Outcome,
    IReadOnlyList<StallValidationError>? ValidationErrors = null);

public enum StallDeleteOutcome
{
    Succeeded,
    NotFound,
    Forbidden,
    Failed
}

public sealed record StallDeleteResult(
    StallDeleteOutcome Outcome,
    string? Message = null);
