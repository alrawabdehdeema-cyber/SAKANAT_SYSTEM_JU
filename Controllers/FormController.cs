using JREST.Data;
using JREST.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using JREST.Services;
using System.Text.RegularExpressions;

namespace JREST.Controllers
{
    public class FormController : BaseController
    {
        private readonly FileStorageService _files;

        public FormController(ApplicationDbContext context, FileStorageService files) : base(context)
        {
            _files = files;
        }

        public override void OnActionExecuting(ActionExecutingContext context)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null || !IsUserInRole("Student"))
            {
                context.Result = RedirectToAction("Login", "Home");
                return;
            }

            base.OnActionExecuting(context);
        }


        // --- نموذج طلب السكن المكون من 8 خطوات ---

        [HttpGet]
        public IActionResult housing_form(bool isNew = true)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Home");
            }

            string currentSemester = GetCurrentSemester();
            string currentAcademicYear = GetCurrentAcademicYear();

            var currentTermApp = _context.HousingApplications
                .Where(h => h.UserId == userId.Value && h.AcademicYear == currentAcademicYear && h.Semester == currentSemester)
                .OrderByDescending(h => h.Id)
                .FirstOrDefault();

            if (currentTermApp != null)
            {
                if (currentTermApp.Status == "قبول نهائي من العميد")
                {
                    TempData["ErrorMessage"] = $"عزيزتي الطالبة، لقد تم قبول طلب السكن الخاص بك للفصل ({currentSemester}) للعام الدراسي ({currentAcademicYear}) بنجاح، ولا يمكنك تقديم طلب جديد لهذا الفصل.";
                    return RedirectToAction("student_home_page", "Student");
                }
                else if (currentTermApp.Status == "قبول أولي من رئيس الشعبة")
                {
                    TempData["ErrorMessage"] = "عزيزتي الطالبة، طلبك قيد التنفيذ، ولا يمكنك تقديم طلب جديد حالياً.";
                    return RedirectToAction("student_home_page", "Student");
                }
                else if (currentTermApp.Status == "مرفوض" || currentTermApp.Status == "مرفوض من العميد")
                {
                    TempData["ErrorMessage"] = $"عزيزتي الطالبة، تم رفض طلب السكن الخاص بك للفصل ({currentSemester}) للعام الدراسي ({currentAcademicYear}).";
                    return RedirectToAction("student_home_page", "Student");
                }

                else if (currentTermApp.Status == "بانتظار قرار")
                {
                    TempData["ErrorMessage"] = "عزيزتي الطالبة، لقد تم استلام طلبك بنجاح، يمكنك متابعة حالة الطلب من خلال حسابك.";

                    return RedirectToAction("student_home_page", "Student");
                }


            }

            // إذا قدمت طلب قبل، ما بتقدر تعمل طلب جديد
            bool hasPreviousRequest = _context.HousingApplications
                .Any(h => h.UserId == userId.Value && h.Status != "قيد التعبئة");

            if (isNew && hasPreviousRequest)
            {
                TempData["ErrorMessage"] = "لديكِ طلب سابق، استخدمي متابعة طلب سابق.";
                return RedirectToAction("student_home_page", "Student");
            }

            ViewBag.IsNew = isNew;
            ViewBag.CurrentSemester = currentSemester;
            ViewBag.CurrentAcademicYear = currentAcademicYear;


            // return View(currentTermApp);

            // إذا متابعة وما في طلب لهالفصل، عبي الثوابت من آخر طلب
            if (!isNew && currentTermApp == null)
            {
                var last = _context.HousingApplications
                    .Where(h => h.UserId == userId.Value)
                    .OrderByDescending(h => h.Id)
                    .FirstOrDefault();

                if (last != null)
                {
                    currentTermApp = new HousingApplication
                    {
                        UniversityId = last.UniversityId,
                        FullName = last.FullName,
                        Major = last.Major,
                        TawjihiGpa = last.TawjihiGpa,
                        Gpa = last.Gpa
                    };
                }
            }

            return View(currentTermApp);
        }
        

        [HttpPost]
        public IActionResult housing_form(HousingApplication model, bool isNew = true)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
            {
                return RedirectToAction("Login", "Home");
            }

            if (!System.Text.RegularExpressions.Regex.IsMatch(model.UniversityId ?? "", "^[0-9]{7}$"))
            {
                TempData["ErrorMessage"] = "الرقم الجامعي يجب أن يكون 7 أرقام.";
                return RedirectToAction("housing_form", new { isNew });
            }

            var activeApp = _context.HousingApplications
                .FirstOrDefault(h => h.UserId == userId.Value &&
                                    (h.Status == "قيد التعبئة" || h.Status == "بانتظار قرار"));

            string currentSemester = GetCurrentSemester();
            string currentAcademicYear = GetCurrentAcademicYear();


            if (activeApp != null)
            {
                activeApp.UniversityId = model.UniversityId;
                activeApp.FullName = model.FullName;
                activeApp.Major = model.Major;
                activeApp.Gpa = model.Gpa;
                activeApp.TawjihiGpa = model.TawjihiGpa;
                activeApp.Semester = currentSemester;
                activeApp.AcademicYear = currentAcademicYear;
                activeApp.Status = "قيد التعبئة";

                // تسجيل إكمال الخطوة الأولى
                MarkStepCompleted(activeApp, 1);
                                _context.HousingApplications.Update(activeApp);
            }
            else
            {
                model.UserId = userId.Value;
                model.Semester = currentSemester;
                model.AcademicYear = currentAcademicYear;
                model.Status = "قيد التعبئة";
                model.SubmissionDate = DateTime.Now;

                //إذا متابعة وما في طلب لهالفصل، عبي الثوابت من آخر طلب **************

                var last = _context.HousingApplications
                .Where(h => h.UserId == userId.Value)
                .OrderByDescending(h => h.Id)
                .FirstOrDefault();

                if (last != null)
                {
                    model.Religion = last.Religion;
                    model.Nationality = last.Nationality;
                    model.BirthDate = last.BirthDate;
                    model.StudentPhone = last.StudentPhone;
                    model.ParentPhone = last.ParentPhone;
                    model.Governorate = last.Governorate;
                    model.HousingType = last.HousingType;
                    model.City = last.City;
                    model.BuildingNumber = last.BuildingNumber;
                    model.Street = last.Street;
                    model.Neighborhood = last.Neighborhood;
                    model.EmergencyContactName = last.EmergencyContactName;
                    model.EmergencyContactPhone = last.EmergencyContactPhone;
                    model.EmergencyContactRelation = last.EmergencyContactRelation;
                }




                MarkStepCompleted(model, 1);
                _context.HousingApplications.Add(model);
            }

            _context.SaveChanges();
            return RedirectToAction("housing_form_step2", new { isNew = isNew });

        }

        public IActionResult housing_form_step2(bool isNew = true)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            ViewBag.IsNew = isNew;

            var application = GetActiveApplication(userId.Value);

            if (application == null)
                return RedirectToAction("housing_form");

            // التحقق من إمكانية الوصول إلى الخطوة
            var stepCheck = EnforceStep(application, 2, isNew);

            if (stepCheck != null)
                return stepCheck;

            return View(application);
        }

        [HttpPost]
       
        public IActionResult SaveStep2(bool isNew, DateTime? enrollmentDate, string studentPhone, string parentPhone, string passportNumber, string maritalStatus, string religion, DateTime? birthDate, string nationality)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            var application = GetActiveApplication(userId.Value);

            if (application == null)
                return RedirectToAction("housing_form");

            // التأكد من أن الطالبة مسموح لها بحفظ الخطوة الثانية
            var stepCheck = EnforceStep(application, 2, isNew);

            if (stepCheck != null)
                return stepCheck;

            DateTime today = DateTime.Today;

            if (birthDate == null ||
                birthDate > today.AddYears(-17) ||
                birthDate < today.AddYears(-40))
            {
                TempData["ErrorMessage"] = "تاريخ الميلاد غير صحيح، العمر لازم يكون بين 17 و40.";
                return RedirectToAction("housing_form_step2", new { isNew });
            }

            application.StudentPhone = studentPhone;
            application.ParentPhone = parentPhone;
            application.PassportNumber = passportNumber ?? "";
            application.MaritalStatus = maritalStatus;
            application.Religion = religion;
            application.BirthDate = birthDate;
            application.Nationality = nationality;

            if (!isNew && enrollmentDate.HasValue)
            {
                application.EnrollmentDate = enrollmentDate.Value;
            }

            // تسجيل إكمال الخطوة الثانية
            MarkStepCompleted(application, 2);

            _context.HousingApplications.Update(application);
            _context.SaveChanges();

            return RedirectToAction("housing_form_step3", new { isNew = isNew });
        }

        public IActionResult housing_form_step3(bool isNew = true)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null) return RedirectToAction("Login", "Home");

            ViewBag.IsNew = isNew;
            ViewBag.CurrentSemester = GetCurrentSemester();
            ViewBag.CurrentAcademicYear = GetCurrentAcademicYear();

            var application = GetActiveApplication(userId.Value);
            if (application == null)
                return RedirectToAction("housing_form");

            // التحقق من إمكانية الوصول إلى الخطوة
            var stepCheck = EnforceStep(application, 3, isNew);

            if (stepCheck != null)
                return stepCheck;

            return View(application);
        }

        [HttpPost]
        [HttpPost]
        public IActionResult SaveStep3(bool isNew, string academicLevel, string academicYear, string housingName, string studyType, string college, string penalties, string pledgeStudentName, string pledgeParentName)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            var application = GetActiveApplication(userId.Value);

            if (application == null)
                return RedirectToAction("housing_form");

            // التأكد من إمكانية الوصول للخطوة الثالثة
            var stepCheck = EnforceStep(application, 3, isNew);

            if (stepCheck != null)
                return stepCheck;

            application.AcademicLevel = academicLevel;
            application.AcademicYear = GetCurrentAcademicYear();
            application.Semester = GetCurrentSemester();

            application.HousingName = housingName;
            application.StudyType = studyType;
            application.College = college;
            application.Penalties = penalties;
            application.PledgeStudentName = pledgeStudentName;
            application.PledgeParentName = pledgeParentName;

            // تسجيل إكمال الخطوة الثالثة
            MarkStepCompleted(application, 3);

            _context.HousingApplications.Update(application);
            _context.SaveChanges();

            return RedirectToAction("housing_form_step4", new { isNew = isNew });
        }

        public IActionResult housing_form_step4(bool isNew = true)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            ViewBag.IsNew = isNew;

            var application = GetActiveApplication(userId.Value);
            if (application == null)
                return RedirectToAction("housing_form");

            // التحقق من إمكانية الوصول إلى الخطوة
            var stepCheck = EnforceStep(application, 4, isNew);

            if (stepCheck != null)
                return stepCheck;

            return View(application);
        }

        [HttpPost]
        public IActionResult SaveStep4(bool isNew, string governorate, string housingType, string city, string? buildingNumber, string? street, string? neighborhood)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            var application = GetActiveApplication(userId.Value);

            if (application == null)
                return RedirectToAction("housing_form");

            // التأكد من إمكانية الوصول للخطوة الرابعة
            var stepCheck = EnforceStep(application, 4, isNew);

            if (stepCheck != null)
                return stepCheck;

            application.Governorate = governorate;
            application.HousingType = housingType;
            application.City = city;
            application.BuildingNumber = buildingNumber ?? "";
            application.Street = street ?? "";
            application.Neighborhood = neighborhood ?? "";

            // تسجيل إكمال الخطوة الرابعة
            MarkStepCompleted(application, 4);

            _context.HousingApplications.Update(application);
            _context.SaveChanges();

            return RedirectToAction("housing_form_step5", new { isNew = isNew });
        }


        public IActionResult housing_form_step5(bool isNew = true)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            ViewBag.IsNew = isNew;

            var application = GetActiveApplication(userId.Value);

            if (application == null)
                return RedirectToAction("housing_form");

            // التحقق من إمكانية الوصول إلى الخطوة
            var stepCheck = EnforceStep(application, 5, isNew);

            if (stepCheck != null)
                return stepCheck;

            return View(application);
        }

        [HttpPost]
        public IActionResult SaveStep5(bool isNew, string? emergencyContactName, string? emergencyContactPhone, string? emergencyContactRelation, string healthInsurance, string medicalCareNeeded, bool hasAllergy, string? allergyDetails, bool hasDisability, string? disabilityDetails, bool needsMedicine, string? medicineDetails)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            var application = GetActiveApplication(userId.Value);

            if (application == null)
                return RedirectToAction("housing_form");

            // التأكد من إمكانية الوصول للخطوة الخامسة
            var stepCheck = EnforceStep(application, 5, isNew);

            if (stepCheck != null)
                return stepCheck;


            application.EmergencyContactName = emergencyContactName ?? "";
            application.EmergencyContactPhone = emergencyContactPhone ?? "";
            application.EmergencyContactRelation = emergencyContactRelation ?? "";
            application.HealthInsurance = healthInsurance;
            application.MedicalCareNeeded = medicalCareNeeded;
            application.HasAllergy = hasAllergy;
            application.AllergyDetails = allergyDetails ?? "";
            application.HasDisability = hasDisability;
            application.DisabilityDetails = disabilityDetails ?? "";
            application.NeedsMedicine = needsMedicine;
            application.MedicineDetails = medicineDetails ?? "";

            // تسجيل إكمال الخطوة الخامسة
            MarkStepCompleted(application, 5);

            _context.HousingApplications.Update(application);
            _context.SaveChanges();

            return RedirectToAction("housing_form_step6", new { isNew = isNew });
        }


        public IActionResult housing_form_step6(bool isNew = true)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            ViewBag.IsNew = isNew;

            var application = GetActiveApplication(userId.Value);
            if (application == null)
                return RedirectToAction("housing_form");

            // التحقق من إمكانية الوصول إلى الخطوة
            var stepCheck = EnforceStep(application, 6, isNew);

            if (stepCheck != null)
                return stepCheck;

            return View(application);
        }
        [HttpPost]
        [HttpPost]
        public IActionResult SaveStep6(bool isNew, bool hasHypertension, bool hasPsychologicalDisorder, bool hasHeartDisease, bool hasEpilepsy, bool hasDiabetes, bool hasAsthma, bool hasCancer)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            var application = GetActiveApplication(userId.Value);

            if (application == null)
                return RedirectToAction("housing_form");

            // التأكد من إمكانية الوصول للخطوة السادسة
            var stepCheck = EnforceStep(application, 6, isNew);

            if (stepCheck != null)
                return stepCheck;

            application.HasHypertension = hasHypertension;
            application.HasPsychologicalDisorder = hasPsychologicalDisorder;
            application.HasHeartDisease = hasHeartDisease;
            application.HasEpilepsy = hasEpilepsy;
            application.HasDiabetes = hasDiabetes;
            application.HasAsthma = hasAsthma;
            application.HasCancer = hasCancer;

            // تسجيل إكمال الخطوة السادسة
            MarkStepCompleted(application, 6);

            _context.HousingApplications.Update(application);
            _context.SaveChanges();

            return RedirectToAction("housing_form_step7", new { isNew = isNew });
        }


        public IActionResult housing_form_step7(bool isNew = true)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            ViewBag.IsNew = isNew;

            var application = GetActiveApplication(userId.Value);
            if (application == null)
                return RedirectToAction("housing_form");

            // التحقق من إمكانية الوصول إلى الخطوة
            var stepCheck = EnforceStep(application, 7, isNew);

            if (stepCheck != null)
                return stepCheck;

            return View(application);
        }

        [HttpPost]
        [HttpPost]
        public IActionResult SaveStep7(bool isNew, bool allowWeekendLeave, bool allowDayTrips, bool allowMultiDayTrips, bool allowTravelAbroad)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            var application = GetActiveApplication(userId.Value);

            if (application == null)
                return RedirectToAction("housing_form");

            // التأكد من إمكانية الوصول للخطوة السابعة
            var stepCheck = EnforceStep(application, 7, isNew);

            if (stepCheck != null)
                return stepCheck;

            application.AllowWeekendLeave = allowWeekendLeave;
            application.AllowDayTrips = allowDayTrips;
            application.AllowMultiDayTrips = allowMultiDayTrips;
            application.AllowTravelAbroad = allowTravelAbroad;

            // تسجيل إكمال الخطوة السابعة
            MarkStepCompleted(application, 7);

            _context.HousingApplications.Update(application);
            _context.SaveChanges();

            return RedirectToAction("housing_form_step8", new { isNew = isNew });
        }


        public IActionResult housing_form_step8(bool isNew = true)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            ViewBag.IsNew = isNew;

            var application = GetActiveApplication(userId.Value);
            if (application == null)
                return RedirectToAction("housing_form");

            // التحقق من إمكانية الوصول إلى الخطوة
            var stepCheck = EnforceStep(application, 8, isNew);

            if (stepCheck != null)
                return stepCheck;

            return View(application);
        }
        [HttpPost]
        public async Task<IActionResult> SaveStep8(bool isNew, IFormFile healthCertificate, IFormFile familyBook, IFormFile? powerOfAttorney, IFormFile guardianId)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            var application = GetActiveApplication(userId.Value);

            if (application == null)
                return RedirectToAction("housing_form");

            // التأكد من إمكانية الوصول للخطوة الثامنة
            var stepCheck = EnforceStep(application, 8, isNew);

            if (stepCheck != null)
                return stepCheck;
            // التحقق من الملفات قبل حفظ أي شي
            string? error =
                _files.Validate(healthCertificate) is string e1 ? $"الشهادة الصحية: {e1}" :
                _files.Validate(familyBook) is string e2 ? $"دفتر العائلة: {e2}" :
                _files.Validate(guardianId) is string e3 ? $"هوية ولي الأمر: {e3}" :
                (powerOfAttorney != null && powerOfAttorney.Length > 0 && _files.Validate(powerOfAttorney) is string e4) ? $"كتاب التوكيل: {e4}" :
                null;

            if (error != null)
            {
                TempData["ErrorMessage"] = error;
                return RedirectToAction("housing_form_step8", new { isNew });
            }

            // حفظ الملف الجديد وحذف القديم (إن وجد)
            async Task<string> Replace(IFormFile file, string? oldName)
            {
                string newName = await _files.SaveAsync(file);
                _files.Delete(oldName);
                return newName;
            }

            application.HealthCertificatePath = await Replace(healthCertificate, application.HealthCertificatePath);
            application.FamilyBookPath = await Replace(familyBook, application.FamilyBookPath);

            if (powerOfAttorney != null && powerOfAttorney.Length > 0)
                application.PowerOfAttorneyPath = await Replace(powerOfAttorney, application.PowerOfAttorneyPath);

            application.GuardianIdPath = await Replace(guardianId, application.GuardianIdPath);

            // تسجيل إكمال الخطوة الثامنة
            MarkStepCompleted(application, 8);

            // تغيير حالة الطلب بعد إكمال جميع الخطوات
            application.Status = "بانتظار قرار";

            _context.HousingApplications.Update(application);

            await _context.SaveChangesAsync();

return RedirectToAction("success_submission", "Student");        }
    }
}

    

