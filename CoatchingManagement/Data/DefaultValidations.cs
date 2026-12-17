namespace CoatchingManagement.Data
{
    public static class MaxLengths
    {
        // Text & Identity Limits
        public const int Name = 50;
        public const int Contact = 11; // Exact 11 digits (e.g., 03001234567)
        public const int CnicDigits = 13; // Raw CNIC digits without hyphens
        public const int CNIC = 15; // 13 digits + 2 hyphens (e.g., 41201-1234567-1)
        public const int Email = 100;
        public const int Profession = 100;
        public const int Remarks = 200;
        public const int Address = 250;
        public const int CertNo = 50;

        // Course & Auth Limits (for Courses, Users & Settings)
        public const int CourseId = 20;
        public const int CourseName = 100;
        public const int PasswordMin = 6;
        public const int PasswordMax = 100;

        // Financial / Numeric Limits (PKR)
        public const int MinFeeAmount = 0;
        public const int MinPayableAmount = 1;
        public const int MaxFeeAmount = 10000000;

        // Media & Upload Defaults
        public const long MaxPhotoBytes = 5 * 1024 * 1024; // 5 MB
        public const int PhotoPreviewMaxDimension = 500;
        public const string AcceptedImageExtensions = "image/jpeg,image/png,image/webp";

        // Dropdown Defaults
        public static readonly string[] Genders = ["Male", "Female", "Other"];
        public static readonly string[] Religions = ["Islam", "Hinduism", "Christianity", "Sikhism", "Other"];
        public static readonly string[] StudentStatuses = ["Active", "Inactive", "Pending"];
        public static readonly string[] CourseStatuses = ["Active", "Inactive"];
        public static readonly string[] PaymentMethods = ["Cash", "EasyPaisa", "JazzCash", "Bank Transfer", "Card"];
    }
}