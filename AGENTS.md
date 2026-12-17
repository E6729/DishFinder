# DishFinder Project Instructions

## Overview

DishFinder is an ASP.NET Core MVC web application targeting **.NET 10** (`net10.0`) with **Entity Framework Core (SQL Server)**, **ASP.NET Core Identity**, **Razor Views**, and **Bootstrap**.

Read `docs/PROJECT_MAP.md` for how features and flows connect.

## Project Structure

- `Controllers/` — MVC controllers (`Home`, `Stalls`, `MenuItems`, `Cart`, `Orders`, `Users`)
- `Models/` — EF Core domain models (`Stall`, `MenuItem`, `Order`, `OrderItem`, `Review`, `Cuisine`, `CartItem`, enums) and `DishFinderDbContext`
- `ViewModels/` — View-specific and form view models
- `Views/` — Razor views (`Views/Shared/_Layout.cshtml` uses Bootstrap)
- `Areas/Identity/` — Scaffolded ASP.NET Core Identity Razor Pages
- `Data/` — `ApplicationUser` (extends `IdentityUser` with `FirstName`, `MiddleName`, `LastName`, and computed `FullName`)
- `Extensions/` — Extension methods (`ClaimsPrincipalExtensions`, `DateTimeExtensions`)
- `Migrations/` — EF Core migrations
- `wwwroot/` — Static assets (CSS, JS, Bootstrap)

## Key Conventions

### Authentication & Authorization
- Three Identity roles are seeded on startup in `Program.cs`: `Customer`, `Vendor`, and `Admin`.
- Use `User.CanManage(ownerId)` from `DishFinder.Extensions.ClaimsPrincipalExtensions` when checking whether the current user is an `Admin` or the owning `Vendor`.
- `SecurityStampValidatorOptions.ValidationInterval` is `TimeSpan.Zero` so role and security-stamp updates take effect immediately.
- Seeded admin credentials come from configuration / User Secrets (`AdminAccount:Email`, `AdminAccount:Password`). Never commit secrets or credentials.
- Ordering actions (Cart, Checkout, My Orders) are allowed for Customer, Vendor, and Admin, not Customer only. Management actions stay restricted by role plus ownership.
- "Orders I placed" and "orders for my stall" are two different lists. Never mix them: placed orders are filtered by the buyer's UserId, incoming orders by StallId.

### Database & EF Core
- Uses SQL Server (`LocalDB` via `ConnectionStrings:DefaultConnection` in `appsettings.json`).
- `Stall.IsActive` defaults to `true`, with a filtered unique index on `StallNumber` for active stalls (`[StallNumber] IS NOT NULL AND [IsActive] = 1`).
- `Order -> Stall` and `OrderItem -> MenuItem` relationships use `DeleteBehavior.Restrict`.
- Monetary fields (`MenuItem.Price`, `OrderItem.UnitPrice`) use decimal precision `(18, 2)`.
- When a model change needs a migration, STOP and tell me what it changes. I approve it and announce it to the team before it is created or applied.

### Dates, Time Zones & Sessions
- Store `DateTime` values in **UTC**.
- Convert timestamps for display using `ToManilaTime()` / `ToManilaTimeString()` from `DishFinder.Extensions.DateTimeExtensions` (`Asia/Manila`).
- Shopping cart state uses ASP.NET Core Session (`AddDistributedMemoryCache` + `AddSession`).

### Code Style
- Nullable reference types and implicit usings are enabled (`<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`).
- Keep controllers focused and use `ViewModels/` for forms and complex views instead of binding directly to EF entities when extra validation or shaping is needed.
- Commit messages: short and imperative, e.g. "Fix: handle empty cart".

## How to work with me (IMPORTANT)
- Do ONE small task at a time, then STOP and wait for me to say "next"
- Never start the next task uninvited. No "while I'm at it" changes
- Before editing, say which files you will touch. After editing, list the changed files and a short manual test checklist (do not paste the diff in chat; the review UI already shows it)
- Make the minimum change in the fewest files. No refactors, renames, or file moves unless the task asks for it
- If something is missing or unclear, ask me before inventing it
- Keep code simple and add short comments I can explain in my defense
- Never claim something works unless you rebuilt and tested it. Say what you couldn't test

## Team decisions (do not re-decide)
- UI wording: "Merchant", "Stall", "Menu Item". The role name "Vendor" stays in code
- Only Admin creates and deactivates stalls, assigns OwnerId, StallNumber, and Location, and promotes/demotes users. Vendors manage only their own stall, menu, and orders
- New accounts always register as Customer
- Merchants (Vendor role) are also customers: they can browse, use the cart, check out, and view their own order history, in addition to managing their own stall
- Promotion adds the Vendor role and demotion removes it. A promoted or demoted user never loses the ability to order
- Merchant ordering from their OWN stall: [DECIDE: blocked / allowed]
- Admin can also order (useful for testing)
- Flash messages: TempData "Success" / "Error", rendered once in _Layout
- Currency: ₱ with two decimals everywhere
- Errors: NotFound for missing records, Forbid for wrong owner
- Don't move files, change namespaces, or reorganize folders
- Stalls with orders are soft-deleted (IsActive), never hard-deleted

## Safety rules
- Don't run Update-Database or create a migration without my approval. Tell me what it changes first
- Don't change routes, [Authorize] attributes, model properties, or form field names unless the task is about them
- Keep POST forms with [ValidateAntiForgeryToken]. State-changing actions are never GET
- Verify ownership on the server, never trust IDs from forms, and never hide a button as the only protection
- Add no new NuGet packages or npm tooling without asking
- Never print or commit secrets, passwords, or connection strings
- Use a throwaway account for lockout tests so demo accounts don't get locked
- Never run `git commit` without confirming first; if asked to "make a commit", clarify whether you want a commit message drafted or an actual git commit executed

## Frontend rules
- Plain Bootstrap 5 and Razor, with no React or build tooling
- Frontend tasks change only views, partials, CSS, and JS: no controller, model, or route changes
- Do not copy third-party branding (logos, mascots, images, text)
- Layout and patterns can be inspired by modern food apps, but the name, logo, and colors are ours
- Brand & theme: **SintaEats** (`wwwroot/images/logo_sintaeats.png`), accent `#C82333`, font `Plus Jakarta Sans`, tokens in `wwwroot/css/site.css` (`--se-accent`, `--se-radius`, `--se-font`)
- Typography: bold (`700`) for headings, titles, labels, buttons, tabs, and nav items; regular (`400`) for descriptions and body copy; keep tab icons static on hover
- Navigation: default `/` route serves `Stalls/Index` ("Discovery", `Home/Index` redirects there), "Menu" links to `MenuItems/Index`, and tab switching uses soft navigation in `wwwroot/js/site.js`
- Merchants see both sets of links: Cart and My Orders (as a buyer), and Manage (their stall and incoming orders). Keep them clearly separated in the account dropdown (Note: Vendor/Admin dropdown links are deferred to a later task; dropdown currently shows Orders, Profile, divider, and Logout)

## Unfinished / known state
- Ratings (`Review` model) are not finished. Top Rated sort stays disabled until they work
- Online payment, notifications, and favorites do not exist. Don't invent them
- Some code may still assume only Customers can order (for example `[Authorize(Roles = "Customer")]` or `User.IsInRole("Customer")` checks). Find and fix these one at a time, only when asked

## Common Commands

```powershell
# Build the project
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'; dotnet build

# Verify compilation while the app is running (avoids apphost lock)
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'; dotnet build --no-restore -p:UseAppHost=false

# Run the application
dotnet run

# Add an EF Core migration (only after my approval)
dotnet ef migrations add <MigrationName>

# Apply pending migrations to the database (only after my approval)
dotnet ef database update
```