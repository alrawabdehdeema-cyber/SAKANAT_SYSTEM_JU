using JREST.Data;
using JREST.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using JREST.Services;

namespace JREST.Controllers
{
    public class StudentController : BaseController
    {
        private readonly FileStorageService _files;

        public StudentController(ApplicationDbContext context, FileStorageService files) : base(context)
        {
            _files = files;
        }

        public IActionResult student_home_page()
        {
            if (!IsUserInRole("Student"))
                return RedirectToAction("Login", "Home");

            return View();
        }

        [HttpGet]
        public async Task<IActionResult> ContinuePreviousRequest()
        {
            if (!IsUserInRole("Student"))
                return RedirectToAction("Login", "Home");
            //لأننا الآن نتحقق من الدور، وليس فقط وجود رقم المستخدم في Session.
            int? userId = HttpContext.Session.GetInt32("UserId");


            // التأكد من وجود طلب سابق تم تقديمه
            bool hasPreviousRequest = await _context.HousingApplications
                .AnyAsync(h => h.UserId == userId.Value
                            && h.Status != "قيد التعبئة");

            if (!hasPreviousRequest)
            {
                TempData["ErrorMessage"] =
                    "لا يوجد لديك طلب سكن سابق. يرجى تقديم طلب جديد أولاً.";

                return RedirectToAction("student_home_page", "Student");
            }

            // إذا لديها طلب سابق، نسمح لها بمتابعة طلب التجديد
            return RedirectToAction("housing_form", "Form", new { isNew = false });
        }



        public IActionResult success_submission()
        {
            if (!IsUserInRole("Student"))
                return RedirectToAction("Login", "Home");

            return View();
        }

        // --- صفحة سجل الطلبات (الهستوري) ---
        [HttpGet]
        public async Task<IActionResult> student_history(int? userId, string? name)
        {
            if (!IsUserInRole("Student"))
                return RedirectToAction("Login", "Home");

            int? currentUserId = HttpContext.Session.GetInt32("UserId");

            if (currentUserId == null)
                return RedirectToAction("Login", "Home");

            // الطالبة تستطيع مشاهدة سجلها فقط
            int targetUserId = currentUserId.Value;

            var studentUser = await _context.Users.FindAsync(targetUserId);

            ViewBag.StudentName = studentUser?.Name ?? "الطالبة";
            ViewBag.TargetUserId = targetUserId;

            var historyList = await _context.HousingApplications
                .Where(h => h.UserId == targetUserId && h.Status != "قيد التعبئة")
                .OrderByDescending(h => h.Id)
                .ToListAsync();

            return View(historyList);
        }

        // --- صفحة إشعارات الطالبة ---
        public async Task<IActionResult> student_notifications()
        {
            if (!IsUserInRole("Student"))
                return RedirectToAction("Login", "Home");

            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            var notifications = await _context.Notifications
                .Where(n => n.UserId == userId.Value)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();

            foreach (var n in notifications) n.IsRead = true;
            await _context.SaveChangesAsync();

            return View(notifications);
        }

        [HttpGet]
        public async Task<IActionResult> ViewMyRequest()
        {
            if (!IsUserInRole("Student"))
                return RedirectToAction("Login", "Home");

            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            var application = await _context.HousingApplications
                .Where(h => h.UserId == userId.Value
                         && h.Status != "قيد التعبئة")
                .OrderByDescending(h => h.Id)
                .FirstOrDefaultAsync();

            if (application == null)
            {
                TempData["InfoMessage"] = "لا يوجد لديك طلب سكن مقدم حالياً.";
                return RedirectToAction("student_home_page", "Student");
            }

            return View("view_my_request", application);
        }
        // --- حفظ تعديلات طلب السكن ---
        [HttpPost]
        public async Task<IActionResult> SaveRequestChanges(
            HousingApplication model,
            IFormFile? healthCertificate,
            IFormFile? familyBook,
            IFormFile? powerOfAttorney,
            IFormFile? guardianId,
            bool deletePowerOfAttorney)
        {
            if (!IsUserInRole("Student"))
                return RedirectToAction("Login", "Home");

            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            // البحث عن نفس الطلب الخاص بالطالبة
            var application = await _context.HousingApplications
                .FirstOrDefaultAsync(h => h.Id == model.Id && h.UserId == userId.Value);

            if (application == null)
            {
                TempData["ErrorMessage"] = "الطلب غير موجود.";
                return RedirectToAction("ViewMyRequest");
            }

            // السماح بالتعديل فقط إذا كان الطلب قيد الحصول على موافقة
            if (application.Status != "بانتظار قرار")
            {
                TempData["ErrorMessage"] = "لا يمكن تعديل الطلب بعد تغيير حالته.";
                return RedirectToAction("ViewMyRequest");
            }

            // تحديث البيانات الأساسية
            application.UniversityId = model.UniversityId;
            application.FullName = model.FullName;
            application.Major = model.Major;
            application.Gpa = model.Gpa;
            application.TawjihiGpa = model.TawjihiGpa;

            // تحديث البيانات الشخصية
            application.StudentPhone = model.StudentPhone;
            application.ParentPhone = model.ParentPhone;
            if (model.PassportNumber != null)
            {
                application.PassportNumber = model.PassportNumber;
            }

            application.MaritalStatus = model.MaritalStatus;
            application.Religion = model.Religion;
            application.BirthDate = model.BirthDate;
            application.Nationality = model.Nationality;

            // تحديث البيانات الدراسية والسكنية
            application.AcademicLevel = model.AcademicLevel;
            application.HousingName = model.HousingName;
            application.StudyType = model.StudyType;
            application.College = model.College;
            application.Penalties = model.Penalties;
            application.PledgeStudentName = model.PledgeStudentName;
            application.PledgeParentName = model.PledgeParentName;

            // تحديث بيانات العنوان السكني الدائم
            application.Governorate = model.Governorate;
            application.HousingType = model.HousingType;
            application.City = model.City;
            application.BuildingNumber = model.BuildingNumber;
            application.Street = model.Street;
            application.Neighborhood = model.Neighborhood;

            // تحديث المعلومات الصحية والتأمين الصحي

            // تحديث بيانات التواصل في حالة الطوارئ
            application.EmergencyContactName = model.EmergencyContactName ?? "";
            application.EmergencyContactPhone = model.EmergencyContactPhone ?? "";
            application.EmergencyContactRelation = model.EmergencyContactRelation ?? "";

            application.HealthInsurance = model.HealthInsurance;
			application.MedicalCareNeeded = model.MedicalCareNeeded;

			application.HasAllergy = model.HasAllergy;
			application.AllergyDetails = model.AllergyDetails ?? "";

			application.HasDisability = model.HasDisability;
			application.DisabilityDetails = model.DisabilityDetails ?? "";

			application.NeedsMedicine = model.NeedsMedicine;
			application.MedicineDetails = model.MedicineDetails ?? "";

			// تحديث الأمراض المزمنة
			application.HasHypertension = model.HasHypertension;
			application.HasPsychologicalDisorder = model.HasPsychologicalDisorder;
			application.HasHeartDisease = model.HasHeartDisease;
			application.HasEpilepsy = model.HasEpilepsy;
			application.HasDiabetes = model.HasDiabetes;
			application.HasAsthma = model.HasAsthma;
			application.HasCancer = model.HasCancer;
			// تحديث صلاحيات المغادرة والسفر
			application.AllowWeekendLeave = model.AllowWeekendLeave;
            application.AllowDayTrips = model.AllowDayTrips;
            application.AllowMultiDayTrips = model.AllowMultiDayTrips;
            application.AllowTravelAbroad = model.AllowTravelAbroad;

            // تحديث الوثائق والمرفقات
            // التحقق من الملفات الجديدة (إن وجدت) قبل أي حفظ
            var uploads = new (IFormFile? file, string name)[]
            {
    (healthCertificate, "الشهادة الصحية"),
    (familyBook, "دفتر العائلة"),
    (powerOfAttorney, "كتاب التوكيل"),
    (guardianId, "هوية ولي الأمر")
            };

            foreach (var (file, name) in uploads)
            {
                if (file != null && file.Length > 0)
                {
                    string? error = _files.Validate(file);
                    if (error != null)
                    {
                        TempData["ErrorMessage"] = $"{name}: {error}";
                        return RedirectToAction("ViewMyRequest");
                    }
                }
            }

            // حفظ الملف الجديد وحذف القديم، وإذا ما في ملف جديد بيضل القديم
            async Task<string?> Replace(IFormFile? file, string? oldName)
            {
                if (file == null || file.Length == 0)
                    return oldName;

                string newName = await _files.SaveAsync(file);
                _files.Delete(oldName);
                return newName;
            }

            application.HealthCertificatePath = await Replace(healthCertificate, application.HealthCertificatePath);
            application.FamilyBookPath = await Replace(familyBook, application.FamilyBookPath);

            if (deletePowerOfAttorney)
            {
                _files.Delete(application.PowerOfAttorneyPath);
                application.PowerOfAttorneyPath = "";
            }
            else
            {
                application.PowerOfAttorneyPath = await Replace(powerOfAttorney, application.PowerOfAttorneyPath);
            }

            application.GuardianIdPath = await Replace(guardianId, application.GuardianIdPath);

            // حفظ التعديلات في نفس السجل بقاعدة البيانات
            await _context.SaveChangesAsync();

            return RedirectToAction("ViewMyRequest");
        }
    }
}


    