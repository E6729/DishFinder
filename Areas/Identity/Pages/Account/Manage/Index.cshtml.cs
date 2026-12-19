using System.ComponentModel.DataAnnotations;
using DishFinder.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DishFinder.Areas.Identity.Pages.Account.Manage;

public class IndexModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public IndexModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager)
    {
        _userManager = userManager;
        _signInManager = signInManager;
    }

    private bool IsAjaxRequest =>
        string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

    private Dictionary<string, string> GetModelErrors() =>
        ModelState
            .Where(kvp => kvp.Value?.Errors.Count > 0)
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value!.Errors.First().ErrorMessage);

    public bool HasPassword { get; set; }
    public DateTime CreatedAt { get; set; }

    [BindProperty]
    public ProfileInputModel ProfileInput { get; set; } = new();

    [BindProperty]
    public EmailInputModel EmailInput { get; set; } = new();

    [BindProperty]
    public PasswordInputModel PasswordInput { get; set; } = new();

    public class ProfileInputModel
    {
        [Required(ErrorMessage = "What's your first name?"), StringLength(50)]
        [Display(Name = "First name")]
        public string FirstName { get; set; } = "";

        [StringLength(50)]
        [Display(Name = "Middle name")]
        public string? MiddleName { get; set; }

        [Required(ErrorMessage = "What's your last name?"), StringLength(50)]
        [Display(Name = "Last name")]
        public string LastName { get; set; } = "";

        [Required(ErrorMessage = "Please enter a valid mobile number.")]
        [RegularExpression(@"^9\d{9}$", ErrorMessage = "Please enter a valid mobile number.")]
        [Display(Name = "Mobile number")]
        public string PhoneNumber { get; set; } = "";
    }

    public class EmailInputModel
    {
        [Required(ErrorMessage = "Please enter a valid email address.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(256)]
        [Display(Name = "Email")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Please enter your current password.")]
        [DataType(DataType.Password)]
        [Display(Name = "Current password")]
        public string CurrentPassword { get; set; } = "";
    }

    public class PasswordInputModel
    {
        [Required(ErrorMessage = "Please enter a valid password.")]
        [DataType(DataType.Password)]
        [Display(Name = "Current password")]
        public string OldPassword { get; set; } = "";

        [Required(ErrorMessage = "Please enter a valid password.")]
        [StringLength(100, ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.", MinimumLength = 8)]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9\s]).{8,100}$",
            ErrorMessage = "Password must include uppercase, lowercase, a number, and a symbol (e.g. !@#$%).")]
        [DataType(DataType.Password)]
        [Display(Name = "New password")]
        public string NewPassword { get; set; } = "";

        [Required(ErrorMessage = "Passwords must match.")]
        [DataType(DataType.Password)]
        [Display(Name = "Confirm new password")]
        [Compare(nameof(NewPassword), ErrorMessage = "Passwords must match.")]
        public string ConfirmPassword { get; set; } = "";
    }

    private static string ExtractNationalMobile(string? storedPhone)
    {
        if (string.IsNullOrWhiteSpace(storedPhone)) return "";
        var trimmed = storedPhone.Trim();
        if (trimmed.StartsWith("+63", StringComparison.Ordinal)) return trimmed[3..];
        if (trimmed.StartsWith("09", StringComparison.Ordinal)) return trimmed[1..];
        return trimmed;
    }

    private async Task LoadAsync(ApplicationUser user, bool loadProfile = true, bool loadEmail = true)
    {
        HasPassword = await _userManager.HasPasswordAsync(user);
        CreatedAt = user.CreatedAt;

        if (loadProfile)
        {
            var phone = await _userManager.GetPhoneNumberAsync(user);
            ProfileInput = new ProfileInputModel
            {
                FirstName = user.FirstName,
                MiddleName = user.MiddleName,
                LastName = user.LastName,
                PhoneNumber = ExtractNationalMobile(phone)
            };
        }

        if (loadEmail)
        {
            EmailInput = new EmailInputModel
            {
                Email = await _userManager.GetEmailAsync(user) ?? ""
            };
        }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
        }

        await LoadAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostProfileAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
        }

        // Validate only the profile section so empty email/password fields are ignored
        ModelState.Clear();
        if (!TryValidateModel(ProfileInput, nameof(ProfileInput)))
        {
            if (IsAjaxRequest) return BadRequest(new { ok = false, errors = GetModelErrors() });
            await LoadAsync(user, loadProfile: false, loadEmail: true);
            return Page();
        }

        user.FirstName = ProfileInput.FirstName.Trim();
        user.MiddleName = string.IsNullOrWhiteSpace(ProfileInput.MiddleName) ? null : ProfileInput.MiddleName.Trim();
        user.LastName = ProfileInput.LastName.Trim();
        user.PhoneNumber = "+63" + ProfileInput.PhoneNumber.Trim();

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            foreach (var error in updateResult.Errors)
            {
                ModelState.AddModelError($"{nameof(ProfileInput)}.{nameof(ProfileInput.FirstName)}", error.Description);
            }
            if (IsAjaxRequest) return BadRequest(new { ok = false, errors = GetModelErrors() });
            await LoadAsync(user, loadProfile: false, loadEmail: true);
            return Page();
        }

        await _signInManager.RefreshSignInAsync(user);
        if (IsAjaxRequest)
        {
            var displayName = string.IsNullOrWhiteSpace(user.FirstName) ? user.UserName : user.FirstName;
            return new JsonResult(new { ok = true, message = "Your profile has been updated.", displayName });
        }
        TempData["Success"] = "Your profile has been updated.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEmailAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
        }

        var hasPassword = await _userManager.HasPasswordAsync(user);
        ModelState.Clear();
        TryValidateModel(EmailInput, nameof(EmailInput));
        if (!hasPassword)
        {
            ModelState.Remove($"{nameof(EmailInput)}.{nameof(EmailInput.CurrentPassword)}");
        }
        if (!ModelState.IsValid)
        {
            if (IsAjaxRequest) return BadRequest(new { ok = false, errors = GetModelErrors() });
            await LoadAsync(user, loadProfile: true, loadEmail: false);
            return Page();
        }

        // Verify password before checking duplicate emails or updating the address
        if (hasPassword && !await _userManager.CheckPasswordAsync(user, EmailInput.CurrentPassword))
        {
            ModelState.AddModelError($"{nameof(EmailInput)}.{nameof(EmailInput.CurrentPassword)}", "Current password is incorrect.");
            if (IsAjaxRequest) return BadRequest(new { ok = false, errors = GetModelErrors() });
            await LoadAsync(user, loadProfile: true, loadEmail: false);
            return Page();
        }

        var currentEmail = await _userManager.GetEmailAsync(user) ?? "";
        var newEmail = EmailInput.Email.Trim();

        if (string.Equals(currentEmail, newEmail, StringComparison.OrdinalIgnoreCase))
        {
            if (IsAjaxRequest) return new JsonResult(new { ok = true, message = "Your email is unchanged." });
            TempData["Success"] = "Your email is unchanged.";
            return RedirectToPage();
        }

        var existingUser = await _userManager.FindByEmailAsync(newEmail);
        if (existingUser != null && existingUser.Id != user.Id)
        {
            ModelState.AddModelError($"{nameof(EmailInput)}.{nameof(EmailInput.Email)}", "That email address is already in use.");
            if (IsAjaxRequest) return BadRequest(new { ok = false, errors = GetModelErrors() });
            await LoadAsync(user, loadProfile: true, loadEmail: false);
            return Page();
        }

        // Update Email and UserName directly since this app does not send confirmation emails
        var setEmailResult = await _userManager.SetEmailAsync(user, newEmail);
        var setUserNameResult = setEmailResult.Succeeded
            ? await _userManager.SetUserNameAsync(user, newEmail)
            : setEmailResult;

        if (!setUserNameResult.Succeeded)
        {
            // Roll back email if username update failed
            if (setEmailResult.Succeeded && !string.IsNullOrEmpty(currentEmail))
            {
                await _userManager.SetEmailAsync(user, currentEmail);
            }
            foreach (var error in setUserNameResult.Errors)
            {
                ModelState.AddModelError($"{nameof(EmailInput)}.{nameof(EmailInput.Email)}", error.Description);
            }
            if (IsAjaxRequest) return BadRequest(new { ok = false, errors = GetModelErrors() });
            await LoadAsync(user, loadProfile: true, loadEmail: false);
            return Page();
        }

        await _userManager.UpdateSecurityStampAsync(user);
        await _signInManager.RefreshSignInAsync(user);
        if (IsAjaxRequest) return new JsonResult(new { ok = true, message = "Your email has been updated." });
        TempData["Success"] = "Your email has been updated.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostPasswordAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
        }

        if (!await _userManager.HasPasswordAsync(user))
        {
            if (IsAjaxRequest) return new JsonResult(new { ok = true, redirectUrl = Url.Page("./SetPassword") });
            return RedirectToPage("./SetPassword");
        }

        ModelState.Clear();
        if (!TryValidateModel(PasswordInput, nameof(PasswordInput)))
        {
            if (IsAjaxRequest) return BadRequest(new { ok = false, errors = GetModelErrors() });
            await LoadAsync(user);
            return Page();
        }

        var changeResult = await _userManager.ChangePasswordAsync(user, PasswordInput.OldPassword, PasswordInput.NewPassword);
        if (!changeResult.Succeeded)
        {
            foreach (var error in changeResult.Errors)
            {
                var key = error.Code == "PasswordMismatch"
                    ? $"{nameof(PasswordInput)}.{nameof(PasswordInput.OldPassword)}"
                    : $"{nameof(PasswordInput)}.{nameof(PasswordInput.NewPassword)}";
                var msg = error.Code == "PasswordMismatch"
                    ? "Current password is incorrect."
                    : error.Description;
                ModelState.AddModelError(key, msg);
            }
            if (IsAjaxRequest) return BadRequest(new { ok = false, errors = GetModelErrors() });
            await LoadAsync(user);
            return Page();
        }

        await _signInManager.RefreshSignInAsync(user);
        if (IsAjaxRequest) return new JsonResult(new { ok = true, message = "Your password has been changed." });
        TempData["Success"] = "Your password has been changed.";
        return RedirectToPage();
    }
}
