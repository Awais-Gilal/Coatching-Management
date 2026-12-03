# ⚡ Quick Start Guide

**For**: Developers & System Administrators  
**Time**: 5 minutes to get started  
**Status**: Ready to deploy  

---

## 🚀 5-Minute Setup

### 1. Database Setup (1 min)
```bash
# Navigate to project
cd CoatchingManagement

# Apply migrations
dotnet ef database update
```

### 2. Run Application (1 min)
```bash
# Start the app
dotnet run

# App opens at: https://localhost:5001
```

### 3. Create Admin Account (2 min)
- App redirects to Register page automatically
- Fill in your details:
  - Full Name: Your name
  - Email: your@email.com
  - Password: 10+ characters
  - Security Question & Answer
- Click "Create Admin Account"
- You're logged in! 🎉

### 4. Test Features (1 min)
- Visit Dashboard
- Try Settings (create new user)
- Try Profile (upload picture)
- Logout and login

---

## 📖 Documentation Map

```
Quick Questions?        → README.md
How do I use this?      → USER_GUIDE.md
How does it work?       → TECHNICAL_GUIDE.md
How do I deploy it?     → README_IMPLEMENTATION.md
What changed?           → CHANGELOG.md
Is it production ready? → VERIFICATION_REPORT.md
Full overview?          → IMPLEMENTATION_SUMMARY.md
```

---

## 🎯 Key URLs

| Feature | URL | Access |
|---------|-----|--------|
| Login | /account/login | Public |
| Register | /account/register | Auto on first run |
| Dashboard | /dashboard | Authenticated users |
| Settings | /admin/settings | Admins only |
| Profile | /profile | Authenticated users |

---

## 🔧 Configuration

**Connection String** in `appsettings.json`:
```json
{
  "ConnectionStrings": {
	"ConStr": "Server=YOUR_SERVER;Database=CoachingDB;Trusted_Connection=true;"
  }
}
```

---

## ✅ Common Commands

```bash
# Build solution
dotnet build

# Run application
dotnet run

# Update database
dotnet ef database update

# Create migration
dotnet ef migrations add MigrationName

# View migrations
dotnet ef migrations list
```

---

## 🆘 Stuck?

| Issue | Solution |
|-------|----------|
| Connection error | Check connection string in appsettings.json |
| Migration failed | Run `dotnet ef database update` again |
| App won't start | Check port 5001 is available |
| Can't login | First run should redirect to Register |
| Settings not visible | You need Admin role (created as first user) |

---

## 📝 What to Remember

✅ First user gets Admin role automatically  
✅ Only Admins can create users afterward  
✅ Passwords minimum 10 characters  
✅ Profile pictures auto-compress if >1MB  
✅ All changes saved automatically  

---

## 🎓 Next Steps

1. **Explore Features**
   - Try creating a user (Settings page)
   - Try uploading a profile picture (Profile page)
   - Try changing your password (Profile page)

2. **Review Code**
   - Check Services folder for business logic
   - Check Pages folder for UI handlers
   - Check Identity folder for auth setup

3. **Customize** (Optional)
   - Add more fields to profile
   - Add additional admin settings
   - Add email notifications
   - Implement password recovery

4. **Deploy**
   - Follow instructions in README_IMPLEMENTATION.md
   - Update connection string
   - Run migrations on target server
   - Test thoroughly

---

## 🔐 Security Reminders

- Passwords: Minimum 10 characters
- Database: Secure your connection string
- Backups: Always backup before updates
- Logs: Monitor for security events
- Updates: Keep .NET runtime updated

---

## 📊 Project Structure

```
CoatchingManagement/
├── Identity/            (Authentication & roles)
├── Services/           (Business logic)
├── Pages/              (UI & handlers)
│   ├── Account/        (Login, Register)
│   ├── Admin/          (Settings)
│   └── Profile.cshtml  (User profile)
├── Components/         (Navigation, Layout)
├── Migrations/         (Database changes)
└── Program.cs          (Startup configuration)
```

---

## 💡 Tips & Tricks

**Admin Quick Access**
- Click "Settings" in navigation (admin only)
- KPI cards show real-time statistics
- Modals appear on same page (no navigation)

**Profile Management**
- Click "My Profile" in navigation
- Upload images (auto-compressed)
- Change password in Password tab

**First-Run Setup**
- First user becomes Admin automatically
- Create additional users from Settings
- Assign roles when creating users

---

## 🎉 You're Ready!

That's it! You now have a fully functional Coaching Management System with:
- ✅ Secure authentication
- ✅ Role-based access control
- ✅ User management dashboard
- ✅ Profile customization
- ✅ Image compression
- ✅ Professional UI

**Happy coding!** 🚀

---

## 📞 Need More Help?

| Topic | File |
|-------|------|
| General usage | USER_GUIDE.md |
| Technical details | TECHNICAL_GUIDE.md |
| Deployment | README_IMPLEMENTATION.md |
| All features | IMPLEMENTATION_SUMMARY.md |
| Quality assurance | VERIFICATION_REPORT.md |
| Changes | CHANGELOG.md |

---

**Last Updated**: November 28, 2026  
**Status**: Production Ready ✅
