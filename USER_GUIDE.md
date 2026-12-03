# Coaching Management System - User Guide

## Getting Started

### First-Time Application Setup

When you start the application for the first time:

1. **Automatic Redirect**: The application automatically detects no users exist and redirects you to the **Registration Page**
2. **Admin Account Creation**: Create your account with:
   - Full Name
   - Email Address
   - Password (minimum 10 characters)
   - Security Question and Answer (for account recovery)
3. **Admin Role Assignment**: Your account is automatically assigned the **Admin** role
4. **Dashboard Access**: After registration, you're automatically redirected to the **Dashboard**

### Subsequent Application Runs

After the first user is created:

1. **Register Page Lock**: Direct access to `/account/register` is blocked for anonymous users
2. **Login Required**: Anonymous users are redirected to the **Login Page**
3. **Default Entry Point**: The **Login Page** becomes the default entry point
4. **New User Creation**: Only authenticated Admins can create new user accounts via the **Admin Settings** page

---

## Admin Features

### Accessing Admin Settings

**Who can access**: Users with the **Admin** role only

**How to access**:
1. Navigate using the navigation menu
2. Click on **Settings** (only visible to Admins)
3. You'll be redirected to `/admin/settings`

### Admin Settings Page

The settings page provides comprehensive user management capabilities:

#### KPI Cards (Dashboard Metrics)
At the top of the Users tab, you'll see three metric cards showing:
- **Total Users**: Overall count of all users in the system
- **Admins**: Number of users with Admin role
- **Employees**: Number of users with Employee role

These metrics update automatically as you add or remove users.

#### Users Data Table

Displays all registered users with:
- **Name**: User's display name
- **Email**: User's email address
- **Role**: Current role (Admin or Employee)
- **Actions**: Edit and Delete buttons

#### Creating New Users

**Method**: "Add New User" button at the top of the users table

**Steps**:
1. Click **"Add New User"** button
2. A modal dialog appears (no page navigation)
3. Fill in required information:
   - Display Name: User's full name
   - Email: Unique email address
   - Password: Minimum 10 characters
   - Confirm Password: Must match password
   - Role: Select Admin or Employee
4. Click **"Create User"** button
5. Success/error message appears

**Notes**:
- Email must be unique (error if duplicate)
- Password must be at least 10 characters
- Only Admins can assign roles during creation
- Users can update personal details themselves later

#### Editing User Roles

**Method**: "Edit" button on each user row

**Steps**:
1. Click the **"Edit"** button for the user
2. Modal dialog shows user details (read-only except for role)
3. Select new role from dropdown
4. Click **"Update Role"** button
5. Role is updated immediately

#### Deleting Users

**Method**: "Delete" button on each user row

**Steps**:
1. Click the **"Delete"** button for the user
2. Confirm the deletion in the confirmation dialog
3. User is removed from the system

**Important**:
- Cannot delete the last remaining Admin account
- Confirmation dialog prevents accidental deletion

#### Tabbed Interface

The settings page has multiple tabs:
- **Users Tab** (currently active): User management interface
- **Other Settings Tab** (placeholder): Future additional settings

---

## User Profile Management

### Accessing Your Profile

**Who can access**: All authenticated users (Admins and Employees)

**How to access**:
1. Click **"My Profile"** in the navigation menu
2. You'll be redirected to `/profile`

### Profile Page Features

The profile page has two tabs:

#### Profile Tab

**Update Personal Information**:
- **Display Name**: Your full name (editable)
- **Email Address**: Your email (read-only)
- **Phone Number**: Optional contact number (editable)

**Profile Picture**:
- Upload an image file (JPEG, PNG, GIF, WebP)
- Maximum file size: 1MB
- **Automatic Compression**: If your image exceeds 1MB:
  - Automatically resized to maximum 500x500 pixels
  - Aspect ratio maintained
  - Compressed to JPEG quality 85 for optimal file size
  - Compressed image is saved to database
- Supported Formats: JPEG, PNG, GIF, WebP
- **Display**: Profile picture shows in profile page and navigation menu

**Save Changes**:
1. Update any fields you want to change
2. For profile picture, click file input and select image
3. Click **"Save Changes"** button
4. Success message confirms update

#### Password Tab

**Change Your Password**:
- **Current Password**: Enter your existing password
- **New Password**: Enter new password (minimum 10 characters)
- **Confirm New Password**: Re-enter new password to confirm

**Steps**:
1. Navigate to Password tab
2. Fill in all three fields
3. Click **"Change Password"** button
4. Success message confirms password change

**Requirements**:
- Current password must be correct
- New password must be minimum 10 characters
- Passwords must match confirmation

---

## Navigation Menu

### Authenticated Users See

**Main Navigation**:
- Dashboard: Quick access to home/dashboard
- Courses: View available courses
- My Profile: Access your profile settings

**Admin-Only Navigation**:
- Add Course
- Register Student
- Manage Employees
- **Settings**: User management interface

**Bottom Navigation**:
- My Profile link (repeating for quick access)
- Sign Out: Logout from the application

### Anonymous Users See

- Sign In: Login page
- Register: Registration page (redirects to Login if users already exist)

---

## Security & Best Practices

### Password Requirements
- Minimum 10 characters
- Used for authentication

### Profile Picture Security
- Uploaded files are validated (image types only)
- File size automatically managed (max 1MB)
- Compressed on server side
- Stored as binary data in database

### Role-Based Access Control
- **Admin Role**: 
  - Access to Settings page
  - Can create, edit, delete users
  - Can assign/modify roles
  - Full system configuration

- **Employee Role**:
  - Can view courses
  - Can update own profile
  - Cannot access admin features

### Account Recovery
- Security Question and Answer required at registration
- Used for future account recovery features
- Stored securely as hash (not plain text)

---

## Common Tasks

### I'm an Admin and need to add a new employee

1. Go to **Settings** (visible in nav for Admins only)
2. Click **"Add New User"** button
3. Fill in:
   - Display Name
   - Email
   - Password (10+ characters)
   - Confirm Password
   - Select "Employee" role
4. Click **"Create User"**
5. Employee receives success notification and can login

### I need to change an employee to an admin

1. Go to **Settings**
2. Find employee in Users table
3. Click **"Edit"** button
4. Change role dropdown to "Admin"
5. Click **"Update Role"**
6. Employee now has Admin privileges

### I need to delete a user

1. Go to **Settings**
2. Find user in Users table
3. Click **"Delete"** button
4. Confirm deletion
5. User is removed from system

**Note**: Cannot delete the last Admin account

### I want to upload a profile picture

1. Go to **My Profile**
2. Stay on **Profile** tab
3. Scroll to "Profile Picture" section
4. Click file input and select image
5. File is automatically validated and compressed if needed
6. Click **"Save Changes"**
7. Picture is now visible in your profile

### I need to change my password

1. Go to **My Profile**
2. Click **Password** tab
3. Enter:
   - Current Password
   - New Password (10+ characters)
   - Confirm New Password
4. Click **"Change Password"**
5. Password is updated successfully

### I forgot my password

Currently, the security question feature is in place for future recovery functionality. Please contact an Admin to reset your password via user account deletion and recreation.

---

## Troubleshooting

### Cannot access Settings page
- **Issue**: Settings link not visible
- **Solution**: You don't have Admin role. Only Admins can access settings.

### Profile picture won't save
- **Issue**: File is not an image or exceeds format limits
- **Solutions**:
  - Ensure file is JPEG, PNG, GIF, or WebP
  - Original file must be valid image
  - System automatically handles files up to 1MB (compresses if larger)

### Cannot delete a user
- **Issue**: Delete button doesn't work or error appears
- **Solution**: 
  - You may be trying to delete the last Admin
  - Check error message for specific reason
  - Try refreshing page and trying again

### Password change failed
- **Issue**: Current password incorrect
- **Solution**:
  - Verify you're entering your CURRENT password correctly
  - Check Caps Lock is off
  - Try logging out and back in if still having issues

---

## Support

For issues or questions:
1. Check this guide for your specific scenario
2. Contact your system administrator
3. Provide details about what you were trying to do when the error occurred

---

## System Requirements

- Modern web browser (Chrome, Firefox, Safari, Edge)
- JavaScript enabled
- Stable internet connection
- Minimum 2GB RAM recommended
- Up-to-date TLS/SSL for secure connections

---

## Version Information

- **Application**: Coaching Management System
- **Features Version**: 1.0
- **Last Updated**: November 28, 2026
- **Database**: SQL Server
- **Framework**: ASP.NET Core with Razor Pages

---

## Feature Roadmap

### Completed ✅
- First-run admin registration
- Role-based access control
- Admin user management
- User profile customization
- Profile picture uploads with compression
- Password management
- Security questions (foundation for recovery)

### Planned 🔜
- Advanced user filtering/search
- Bulk user operations
- Email notifications for new accounts
- Two-factor authentication
- Security question-based password recovery
- User activity audit logging
- Advanced admin settings
- User role history tracking
