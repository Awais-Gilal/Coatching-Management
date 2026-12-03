# Technical Implementation Guide

## Architecture Overview

The coaching management system uses ASP.NET Core Razor Pages with Entity Framework Core for data persistence and Microsoft Identity for authentication and authorization.

```
Application Architecture
├── Presentation Layer (Razor Pages & Components)
│   ├── Pages/Account/* (Authentication pages)
│   ├── Pages/Admin/* (Admin management)
│   ├── Pages/Dashboard.cshtml
│   ├── Pages/Profile.cshtml
│   └── Components/Layout/* (Navigation)
├── Business Logic Layer (Services)
│   ├── UserService
│   └── ImageService
├── Data Access Layer (EF Core)
│   ├── AppDbContext
│   └── Migrations
└── Identity & Security
	├── ApplicationUser (identity model)
	└── Identity seeding & configuration
```

## Database Schema

### ApplicationUser (extends IdentityUser)

```csharp
public class ApplicationUser : IdentityUser
{
	public string DisplayName { get; set; }
	public string SecurityQuestion { get; set; }
	public string SecurityAnswerHash { get; set; }
	public byte[]? ProfilePicture { get; set; }
	public string ProfilePictureContentType { get; set; }
}
```

**New Fields** (Added in migration `AddProfilePictureToUser`):
- `ProfilePicture`: Nullable byte array storing compressed image data
- `ProfilePictureContentType`: Stores MIME type (default: "image/jpeg")

**Related Tables** (via EntityFrameworkCore):
- `AspNetUserRoles`: Links users to roles
- `AspNetRoles`: Contains Admin and Employee roles
- Other standard ASP.NET Identity tables

## Core Services

### UserService (IUserService)

**Purpose**: Business logic for user operations

**Key Methods**:
```csharp
Task<ApplicationUser?> GetUserByIdAsync(string userId)
Task<ApplicationUser?> GetUserByEmailAsync(string email)
Task<List<ApplicationUser>> GetAllUsersAsync()
Task<List<ApplicationUser>> GetUsersByRoleAsync(string role)
Task<int> GetTotalUsersAsync()
Task<int> GetTotalAdminsAsync()
Task<int> GetTotalEmployeesAsync()
Task<bool> UpdateUserAsync(ApplicationUser user)
Task<bool> DeleteUserAsync(string userId)
Task<bool> UpdateUserRoleAsync(string userId, string role)
```

**Usage Examples**:
```csharp
// In Settings.cshtml.cs
var allUsers = await _userService.GetAllUsersAsync();
var adminCount = await _userService.GetTotalAdminsAsync();
var success = await _userService.UpdateUserRoleAsync(userId, IdentityRoles.Admin);
```

### ImageService (IImageService)

**Purpose**: Image compression and optimization

**Key Methods**:
```csharp
Task<byte[]?> CompressImageAsync(IFormFile file, int maxSizeBytes = 1_000_000)
string GetContentType(IFormFile file)
```

**Compression Algorithm**:
1. Validate file is not null and has content
2. If file size ≤ 1MB: return as-is
3. If file size > 1MB:
   - Load image into memory using `Image.FromStream()`
   - Calculate new dimensions maintaining aspect ratio:
	 - If width > 500px or height > 500px:
	 - Ratio = min(500/width, 500/height)
	 - NewWidth = width × ratio
	 - NewHeight = height × ratio
   - Create new Bitmap with calculated dimensions
   - Draw original image onto resized bitmap
   - Save as JPEG with quality 85
   - Return compressed byte array

**Usage Examples**:
```csharp
// In Profile.cshtml.cs
var compressedImage = await _imageService.CompressImageAsync(file, 1_000_000);
if (compressedImage != null)
{
	user.ProfilePicture = compressedImage;
	user.ProfilePictureContentType = _imageService.GetContentType(file);
}
```

**Supported Formats**:
- Input: JPEG, PNG, GIF, WebP (validated via content-type)
- Output: JPEG (quality 85)

## Page Models & Handlers

### Register (Pages/Account/Register.cshtml.cs)

**Key Features**:
- `OnGetAsync()`: Checks if first-run, redirects if necessary
- `OnPostAsync()`: Creates user, assigns role based on user count
- First user → Admin role
- Subsequent users → Employee role

**Key Decision Points**:
```csharp
var userCount = await userManager.Users.CountAsync();
IsFirstRun = userCount == 0;

// Assign role based on first-run status
var role = IsFirstRun ? IdentityRoles.Admin : IdentityRoles.Employee;
```

**Validation**:
- Display Name: 1-100 characters
- Email: Valid format, unique
- Password: Minimum 10 characters
- Confirm Password: Must match Password
- Security Question: Must be from predefined list
- Security Answer: 2-200 characters

### Login (Pages/Account/Login.cshtml.cs)

**Key Features**:
- `OnGetAsync()`: Redirects to Register if no users exist
- `OnPostAsync()`: Authenticates user with account lockout protection
- Account lockout: 5 failed attempts, 15-minute lockout

**Validation**:
- Email: Required, valid format
- Password: Required

### Admin Settings (Pages/Admin/Settings.cshtml.cs)

**Authorization**: `[Authorize(Roles = "Admin")]`

**Page Handlers**:
1. `OnGetAsync()`: Loads all users and KPI metrics
2. `OnPostAsync()`: Creates new user (default form submission)
3. `OnPostDeleteAsync()`: Deletes user, prevents last admin deletion
4. `OnPostChangeRoleAsync()`: Updates user role

**Key Methods**:
```csharp
private async Task LoadUsers()
{
	Users = await _userService.GetAllUsersAsync();
	TotalUsers = await _userService.GetTotalUsersAsync();
	TotalAdmins = await _userService.GetTotalAdminsAsync();
	TotalEmployees = await _userService.GetTotalEmployeesAsync();
}
```

**Validation**:
- Display Name: 1-100 characters
- Email: Valid format, unique
- Password: Minimum 10 characters
- Role: Must be Admin or Employee

**Business Logic**:
- Prevents duplicate emails
- Prevents deletion of last admin
- Automatically manages role membership
- Shows success/error messages after operations

### Profile (Pages/Profile.cshtml.cs)

**Authorization**: `[Authorize]` (all authenticated users)

**Page Handlers**:
1. `OnGetAsync()`: Loads current user profile
2. `OnPostUpdateProfileAsync()`: Updates profile + picture
3. `OnPostChangePasswordAsync()`: Changes password
4. `OnGetProfilePictureAsync()`: Returns image binary data

**Key Methods**:
```csharp
private async Task LoadUser()
{
	var user = await _userManager.GetUserAsync(User);
	if (user != null)
	{
		CurrentUser = user;
		GenerateProfilePictureUrl();
	}
}

private void GenerateProfilePictureUrl()
{
	if (CurrentUser?.ProfilePicture != null && CurrentUser.ProfilePicture.Length > 0)
	{
		ProfilePictureUrl = Url.Page("/Profile", "ProfilePicture");
	}
}
```

**Image Upload Validation**:
```csharp
var allowedTypes = new[] { "image/jpeg", "image/png", "image/gif", "image/webp" };
if (!allowedTypes.Contains(file.ContentType.ToLowerInvariant()))
{
	ModelState.AddModelError("ProfilePictureFile", "Only image files allowed");
}
```

**Active Tab Management**:
```csharp
public string ActiveTab { get; set; } = "profile";
// Set to "password" when processing password changes
// Set to "profile" when processing profile updates
```

### Dashboard (Pages/Dashboard.cshtml.cs)

**Authorization**: `[Authorize]`

**Key Features**:
- Loads current user info from claims
- Checks if user has Admin role
- Displays role-specific notifications

```csharp
public void OnGet()
{
	UserName = User.FindFirst("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name")?.Value ?? "User";
	UserEmail = User.FindFirst("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress")?.Value ?? string.Empty;
	IsAdmin = User.IsInRole(IdentityRoles.Admin);
}
```

## Identity Configuration

### Program.cs Setup

```csharp
// Identity services
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
	options.User.RequireUniqueEmail = true;
	options.Password.RequiredLength = 10;
	options.Lockout.MaxFailedAccessAttempts = 5;
	options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// Cookie configuration
builder.Services.ConfigureApplicationCookie(options =>
{
	options.LoginPath = "/account/login";
	options.AccessDeniedPath = "/account/access-denied";
});

// Service registration
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IImageService, ImageService>();
```

### Identity Seeder

**Purpose**: Initialize roles and optional seed admin user

**Features**:
- Creates Admin and Employee roles if they don't exist
- Skips user seeding if any users already exist (supports first-run setup)
- Optionally creates initial admin from configuration

```csharp
var userCount = await userManager.Users.CountAsync();
if (userCount > 0)
{
	return; // Skip seeding if users exist
}

// Optional: Seed initial admin from configuration
var adminEmail = configuration["InitialAdmin:Email"];
var adminPassword = configuration["InitialAdmin:Password"];
if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
{
	return; // No configuration provided
}
```

## First-Run Detection Logic

### Flow Diagram

```
Application Start
	↓
Request to Login or Register
	↓
Check Users.CountAsync()
	↓
No users (0) → Redirect to Register
Exists (>0) → Allow Login, Block Register
	↓
On Register (First User)
	↓
Create User + Assign Admin Role
	↓
SignIn + Redirect to Dashboard
```

### Key Code Points

**Login.cshtml.cs - OnGetAsync()**:
```csharp
var userCount = await userManager.Users.CountAsync();
if (userCount == 0)
{
	return LocalRedirect(Url.Content("~/account/register"));
}
```

**Register.cshtml.cs - OnGetAsync()**:
```csharp
IsFirstRun = !await userManager.Users.AnyAsync();

if (!IsFirstRun && !User.Identity?.IsAuthenticated == true)
{
	return LocalRedirect(Url.Content("~/account/login"));
}
```

**Register.cshtml.cs - OnPostAsync()**:
```csharp
var userCount = await userManager.Users.CountAsync();
IsFirstRun = userCount == 0;

var role = IsFirstRun ? IdentityRoles.Admin : IdentityRoles.Employee;
var roleResult = await userManager.AddToRoleAsync(user, role);
```

## Role-Based Access Control

### Authorization Attributes

**Admin-Only Access**:
```csharp
[Authorize(Roles = "Admin")]
public class SettingsModel : PageModel { }
```

**All Authenticated Users**:
```csharp
[Authorize]
public class ProfileModel : PageModel { }
```

**Navigation Authorization**:
```razor
<AuthorizeView Roles="Admin">
	<div class="nav-item px-3">
		<NavLink class="nav-link" href="admin/settings">Settings</NavLink>
	</div>
</AuthorizeView>
```

### Authorization Checks

```csharp
// In page handlers
if (!User.IsInRole(IdentityRoles.Admin))
{
	return Forbid();
}

// Get role from user
var roles = await _userManager.GetRolesAsync(user);
bool isAdmin = roles.Contains(IdentityRoles.Admin);
```

## Migration & Database

### Migration File Structure

```
Migrations/
├── 20261128051853_AddIdentityAccounts.cs
├── 20261128051853_AddIdentityAccounts.Designer.cs
├── 20261128151527_AddProfilePictureToUser.cs
├── 20261128151527_AddProfilePictureToUser.Designer.cs
└── AppDbContextModelSnapshot.cs
```

### Latest Migration: AddProfilePictureToUser

**Up Method**:
```csharp
protected override void Up(MigrationBuilder migrationBuilder)
{
	migrationBuilder.AddColumn<byte[]>(
		name: "ProfilePicture",
		table: "AspNetUsers",
		type: "varbinary(max)",
		nullable: true);

	migrationBuilder.AddColumn<string>(
		name: "ProfilePictureContentType",
		table: "AspNetUsers",
		type: "nvarchar(max)",
		nullable: false,
		defaultValue: "image/jpeg");
}
```

### Running Migrations

```bash
# Apply all pending migrations
dotnet ef database update

# Create new migration
dotnet ef migrations add MigrationName

# Remove last migration
dotnet ef migrations remove
```

## Security Best Practices Implemented

### Password Security
- Minimum 10 characters enforced
- Uses ASP.NET Identity password hashing
- Password hashes never stored in plain text
- Password comparison uses secure algorithms

### Image Security
- File type validation (images only)
- File size limits (1MB maximum)
- Compression reduces attack surface
- Stored as binary in database (not filesystem)

### Authorization
- Attribute-based authorization on all sensitive pages
- Role checks in page handlers
- Forbid() on unauthorized access attempts
- Configuration via Identity options

### Input Validation
- Server-side validation on all inputs
- ModelState checking before operations
- Email uniqueness enforced
- Special characters handled safely

### Database Security
- Entity Framework Core parameterized queries
- No SQL injection vulnerabilities
- Proper EF migrations for schema changes

## Performance Considerations

### Image Compression
- **Client Benefit**: Reduced storage space
- **Performance Impact**: Minimal (compression happens on demand)
- **Quality Trade-off**: JPEG quality 85 (good balance)

### Database Queries
- Async/await throughout for I/O efficiency
- Single queries for user loads
- Role checks use in-memory role manager
- No N+1 query problems

### Caching
- User information loaded on demand
- Roles managed by Identity framework
- No explicit caching (suitable for small-to-medium systems)

## Deployment Checklist

- [ ] Database connection string configured
- [ ] Run `dotnet ef database update` to apply migrations
- [ ] Configure SSL certificates
- [ ] Set up backup strategy
- [ ] Configure email (if adding notifications)
- [ ] Test first-run flow
- [ ] Test admin user creation
- [ ] Test role-based access
- [ ] Test profile picture upload
- [ ] Verify password hashing
- [ ] Enable HTTPS redirect
- [ ] Configure CORS if needed
- [ ] Set up monitoring/logging
- [ ] Test account lockout mechanism

## Troubleshooting Guide

### Users table not created
**Solution**: Run `dotnet ef database update` to apply migrations

### First-run doesn't redirect to register
**Solution**: Clear browser cache, check user count in database

### Profile picture not saving
**Solution**: Check System.Drawing.Common is installed, verify file is valid image

### Cannot delete last admin
**Solution**: This is intentional for security; create another admin first

### Role not updating
**Solution**: Verify user exists, check role names match constants in IdentityRoles

## Future Enhancement Points

1. **Implement Security Question Recovery**
   - Use SecurityAnswer hash for password reset flow
   - Create password recovery page

2. **Add Email Notifications**
   - Notify admins of new account creation
   - Send welcome emails to new users

3. **Implement Two-Factor Authentication**
   - Use TOTP provider
   - Add authenticator setup page

4. **Add Audit Logging**
   - Log user creation/modification/deletion
   - Track admin actions
   - Create audit reports

5. **Enhance Filtering**
   - Add search by name/email
   - Add date range filters
   - Implement sorting on table columns

6. **Add Bulk Operations**
   - Bulk delete with confirmation
   - Bulk role assignment
   - Bulk export to CSV

## Code Quality Standards

- Use modern C# 10+ features (nullable reference types, records, etc.)
- Follow ASP.NET Core naming conventions
- Use dependency injection throughout
- Implement async/await for I/O operations
- Add XML documentation comments on public APIs
- Write defensive code with null checks
- Use meaningful variable names
- Keep methods focused and testable

---

## Support & Maintenance

For technical issues:
1. Check this guide for solutions
2. Review error messages carefully
3. Check application logs
4. Verify database connectivity
5. Contact development team with error details and steps to reproduce
