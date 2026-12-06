using CoatchingManagement.Models;
using CoatchingManagement.Models.Dtos;
using CoatchingManagement.Services.Results;

namespace CoatchingManagement.Services.Helpers
{
    public class StudentIdHelper
    {
        private const string Prefix = "STU";
        public static string FormatStudentId(int year, int month, int sequenceNo)
        {
           
            return $"{Prefix}-{year:D4}-{month:D2}{sequenceNo:D2}";
        }

        // Formatted String ("STU-2026-1004") -> DB Composite Keys
        public static bool TryParseStudentId(string formattedId, out int year, out int month, out int sequenceNo)
        {
            year = 0;
            month = 0;
            sequenceNo = 0;

            if (string.IsNullOrWhiteSpace(formattedId)) return false;

            // Split "STU-2026-1004" by '-'
            var parts = formattedId.Split('-');
            if (parts.Length != 3 || parts[0] != Prefix) return false;

            // Part 1: Year ("2026")
            if (!int.TryParse(parts[1], out year)) return false;

            // Part 2: Month & Sequence Combined ("1004")
            string combinedDigits = parts[2];
            if (combinedDigits.Length != 4) return false;

            // Extract Month (First 2 digits -> "10")
            if (!int.TryParse(combinedDigits.Substring(0, 2), out month)) return false;

            // Extract Sequence Number (Last 2 digits -> "04")
            if (!int.TryParse(combinedDigits.Substring(2, 2), out sequenceNo)) return false;

            return true;
        }
    }
}
