namespace CoatchingManagement.Data
{
    public static class MaxLengths
    {
        public const int Name = 100;
        public const int Contact = 11; // Exact 11 digits (e.g., 03001234567)
        public const int CNIC = 15; // 13 digits + 2 hyphens (e.g., 41201-1234567-1)
        public const int Email = 100;
        public const int Profession = 100;
        public const int Remarks = 200;
        public const int Address = 250;

        // Media & Upload Defaults
        public const long MaxPhotoBytes = 5 * 1024 * 1024; // 5 MB
        public const string AcceptedImageExtensions = "image/jpeg,image/png,image/webp";

        // Dropdown Defaults
        public static readonly string[] Genders = ["Male", "Female", "Other"];
        public static readonly string[] Religions = ["Islam", "Hinduism", "Christianity", "Sikhism", "Other"];
        public static readonly string[] StudentStatuses = ["Active", "Inactive", "Pending"];
        public static readonly string[] PaymentMethods = ["Cash", "EasyPaisa", "JazzCash", "Bank Transfer", "Card"];
    }
}