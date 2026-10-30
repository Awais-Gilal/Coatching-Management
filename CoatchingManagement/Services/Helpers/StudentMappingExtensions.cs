//using CoatchingManagement.Models;
//using CoatchingManagement.

//namespace CoatchingManagement.Services.Helpers
//{
//    public class StudentMappingExtensions
//    {
//        private const string DefaultBranchCode = "DwRdh";

//        // 1. Convert Entity -> DTO (Formatting ID for UI)
//        public static StudentDto ToDto(this Student student, string branchCode = DefaultBranchCode)
//        {
//            return new StudentDto
//            {
//                FormattedStdId = $"{branchCode}-{student.KeyYear:D4}-{student.KeyMon:D2}-{student.KeyNo:D2}",
//                StudentName = student.StudentName,
//                Gender = student.Gender,
//                Caste = student.Caste,
//                FormB = student.FormB,
//                DOB = student.DOB,
//                Religion = student.Religion,
//                Email = student.Email,
//                Contact = student.Contact,
//                Status = student.Status,
//                EntryDate = student.EntryDate,
//                ProfilePicture = student.ProfilePicture,
//                FatherName = student.FatherName,
//                FatherCNIC = student.FatherCNIC,
//                FatherContact = student.FatherContact,
//                Address = student.Address,
//                Profession = student.Profession,
//                UpdatedDate = student.UpdatedDate
//            };
//        }

//        // 2. Parse Frontend String ID -> (Year, Month, SequenceNo)
//        public static bool TryParseFormattedId(string formattedId, out int year, out int month, out int no)
//        {
//            year = 0;
//            month = 0;
//            no = 0;

//            if (string.IsNullOrWhiteSpace(formattedId)) return false;

//            // Split "DwRdh-2026-10-04" by '-'
//            var parts = formattedId.Split('-');
//            if (parts.Length < 4) return false;

//            bool isYearValid = int.TryParse(parts[1], out year);
//            bool isMonValid = int.TryParse(parts[2], out month);
//            bool isNoValid = int.TryParse(parts[3], out no);

//            return isYearValid && isMonValid && isNoValid;
//        }
//    }
//}
