using System.Diagnostics;
using JREST.Data;
using JREST.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JREST.Controllers
{
    public class AdminController : BaseController

        
    {

        public AdminController(ApplicationDbContext context) : base(context) { }
       
        public async Task<IActionResult> dean_home_page(string status)
        {
            var access = RequireRole("dean");
            if (access != null) return access;

            var query = _context.HousingApplications.AsQueryable();

            if (!string.IsNullOrEmpty(status))
            {
                if (status == "قبول أولي من رئيس الشعبة")
                {
                    query = query.Where(h => h.Status == "قبول أولي من رئيس الشعبة");
                }
                else if (status == "قبول نهائي من العميد")
                {
                    query = query.Where(h => h.Status == "قبول نهائي من العميد");
                }
                else if (status == "مرفوض من العميد")
                {
                    query = query.Where(h => h.Status == "مرفوض من العميد");
                }
            }
            else
            {
                query = query.Where(h => h.Status == "قبول أولي من رئيس الشعبة");
            }

            var applications = await query.OrderByDescending(h => h.Id).ToListAsync();

            ViewBag.DeanPendingCount = await _context.HousingApplications.CountAsync(h => h.Status == "قبول أولي من رئيس الشعبة");
            ViewBag.DeanApprovedCount = await _context.HousingApplications.CountAsync(h => h.Status == "قبول نهائي من العميد");
            ViewBag.DeanRejectedCount = await _context.HousingApplications.CountAsync(h => h.Status == "مرفوض من العميد");
            ViewBag.CurrentFilter = status ?? "قبول أولي من رئيس الشعبة";

            return View(applications);
        }
        // --- عرض سجل طلبات الطالبة حسب UserId ---
     
        [HttpGet]
        public async Task<IActionResult> student_history(int userId, string? name)
        {
            var access = RequireRole("head");
            if (access != null) return access;

            var applications = await _context.HousingApplications
                .Where(h => h.UserId == userId)
                .OrderByDescending(h => h.Id)
                .ToListAsync();

            ViewBag.StudentName = name;
            ViewBag.TargetUserId = userId;

            return View(applications);
        }

        // --- قبول الطلب نهائياً من قبل العميد وإرسال إشعار للطالبة ولرئيس الشعبة ---
        [HttpPost]
        public async Task<IActionResult> DeanApproveApplication(int id)
        {
            var access = RequireRole("dean");
            if (access != null) return access;

            var application = await _context.HousingApplications.FindAsync(id);
            if (application != null && application.Status == "قبول أولي من رئيس الشعبة")
            {
                application.Status = "قبول نهائي من العميد";
                _context.HousingApplications.Update(application);

                var studentNotification = new Notification
                {
                    UserId = application.UserId,
                    Message = $"عزيزتي الطالبة، تهانينا! تم قبول طلب السكن الخاص بك نهائياً للفصل ({application.Semester}) للعام الدراسي ({application.AcademicYear}).",
                    CreatedAt = DateTime.Now
                };
                _context.Notifications.Add(studentNotification);

                var headUser = await _context.Users
                    .FirstOrDefaultAsync(u => u.Role.ToLower().Trim() == "head");

                if (headUser != null)
                {
                    var headNotification = new Notification
                    {
                        UserId = headUser.Id,
                        Message = $"تم قبول طلب السكن للطالبة ({application.FullName}) من قبل العميد بنجاح.",
                        CreatedAt = DateTime.Now
                    };
                    _context.Notifications.Add(headNotification);
                }

                await _context.SaveChangesAsync();
            }

            return RedirectToAction("dean_home_page" , "Admin");
        }

        // --- قبول جميع الطلبات المحددة جماعياً من قبل العميد ---
        [HttpPost]
        public async Task<IActionResult> DeanApproveMultiple(List<int> selectedIds)
        {
            var access = RequireRole("dean");
            if (access != null) return access;

            if (selectedIds != null && selectedIds.Any())
            {
                var applications = await _context.HousingApplications
                    .Where(a => selectedIds.Contains(a.Id) && a.Status == "قبول أولي من رئيس الشعبة")
                    .ToListAsync();

                var headUser = await _context.Users
                    .FirstOrDefaultAsync(u => u.Role.ToLower().Trim() == "head");

                foreach (var application in applications)
                {
                    application.Status = "قبول نهائي من العميد";
                    _context.HousingApplications.Update(application);

                    var studentNotification = new Notification
                    {
                        UserId = application.UserId,
                        Message = $"عزيزتي الطالبة، تهانينا! تم قبول طلب السكن الخاص بك نهائياً للفصل ({application.Semester}) للعام الدراسي ({application.AcademicYear}).",
                        CreatedAt = DateTime.Now
                    };
                    _context.Notifications.Add(studentNotification);

                    if (headUser != null)
                    {
                        var headNotification = new Notification
                        {
                            UserId = headUser.Id,
                            Message = $"تم قبول طلب السكن للطالبة ({application.FullName}) من قبل العميد بنجاح.",
                            CreatedAt = DateTime.Now
                        };
                        _context.Notifications.Add(headNotification);
                    }
                }

                await _context.SaveChangesAsync();
            }

            return RedirectToAction("dean_home_page" , "Admin");
        }

        // --- رفض جميع الطلبات المحددة جماعياً من قبل العميد ---
        [HttpPost]
        public async Task<IActionResult> DeanRejectMultiple(List<int> selectedIds)
        {
            var access = RequireRole("dean");
            if (access != null) return access;

            if (selectedIds != null && selectedIds.Any())
            {
                var applications = await _context.HousingApplications
                    .Where(a => selectedIds.Contains(a.Id) && a.Status == "قبول أولي من رئيس الشعبة")
                    .ToListAsync();

                var headUser = await _context.Users
                    .FirstOrDefaultAsync(u => u.Role.ToLower().Trim() == "head");

                foreach (var application in applications)
                {
                    application.Status = "مرفوض من العميد";
                    _context.HousingApplications.Update(application);

                    var studentNotification = new Notification
                    {
                        UserId = application.UserId,
                        Message = $"عزيزتي الطالبة، تم رفض طلب السكن الخاص بك للفصل ({application.Semester}) للعام الدراسي ({application.AcademicYear}).",
                        CreatedAt = DateTime.Now
                    };
                    _context.Notifications.Add(studentNotification);

                    if (headUser != null)
                    {
                        var headNotification = new Notification
                        {
                            UserId = headUser.Id,
                            Message = $"تم رفض طلب السكن للطالبة ({application.FullName}) من قبل العميد.",
                            CreatedAt = DateTime.Now
                        };
                        _context.Notifications.Add(headNotification);
                    }
                }

                await _context.SaveChangesAsync();
            }

            return RedirectToAction("dean_home_page", "Admin");
        }

        // --- صفحة رئيس الشعبة (مع دعم الفلاتر التفاعلية للعدادات) ---
        public async Task<IActionResult> head_home_page(string status)
        {
            var access = RequireRole("head");
            if (access != null) return access;
            var query = _context.HousingApplications.AsQueryable();

            if (!string.IsNullOrEmpty(status))
            {
                if (status == "بانتظار قرار")
                {
                    query = query.Where(h => h.Status == "بانتظار قرار");
                }
                else if (status == "قبول أولي من رئيس الشعبة")
                {
                    query = query.Where(h => h.Status == "قبول أولي من رئيس الشعبة" || h.Status == "قبول نهائي من العميد");
                }
                else if (status == "مرفوض")
                {
                    query = query.Where(h => h.Status == "مرفوض");
                }
            }
            else
            {
                query = query.Where(h => h.Status == "بانتظار قرار");
            }

            var applications = await query.OrderByDescending(h => h.Id).ToListAsync();

            ViewBag.PendingCount = await _context.HousingApplications.CountAsync(h => h.Status == "بانتظار قرار"); ViewBag.HeadApprovedCount = await _context.HousingApplications.CountAsync(h => h.Status == "قبول أولي من رئيس الشعبة" || h.Status == "قبول نهائي من العميد");
            ViewBag.HeadRejectedCount = await _context.HousingApplications.CountAsync(h => h.Status == "مرفوض");
            ViewBag.CurrentFilter = status ?? "بانتظار قرار";

            return View(applications);
        }

        // --- قبول الطلب من قبل رئيس الشعبة (تحويله للعميد بدون إشعار للطالبة) ---
        [HttpPost]
        public async Task<IActionResult> HeadApproveApplication(int id)
        {
            var access = RequireRole("head");
            if (access != null) return access;


            var application = await _context.HousingApplications.FindAsync(id);
            if (application != null && application.Status == "بانتظار قرار")
            {
                application.Status = "قبول أولي من رئيس الشعبة";
                _context.HousingApplications.Update(application);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction("head_home_page" , "Admin");
        }

        // --- فتح صفحة سبب الرفض مع استقبال رقم الطلب ---
        public async Task<IActionResult> rejection_reason(int id)
        {
            var application = await _context.HousingApplications
                .FindAsync(id);

            if (application == null)
                return NotFound();

            if (application.Status == "بانتظار قرار")
            {
                var access = RequireRole("head");
                if (access != null) return access;
            }
            else if (application.Status == "قبول أولي من رئيس الشعبة")
            {
                var access = RequireRole("dean");
                if (access != null) return access;
            }
            else
            {
                return Forbid();
            }

            ViewBag.ApplicationId = id;
            ViewBag.UserRole = HttpContext.Session.GetString("UserRole");
            return View();
        }


        // --- حفظ سبب الرفض وتحديث حالة الطلب وإرسال إشعار للطالبة ولرئيس الشعبة إذا كان الرفض من العميد ---
        [HttpPost]
        public async Task<IActionResult> SubmitRejectionReason(int id, string? reason)
        {
            var application = await _context.HousingApplications.FindAsync(id);

            if (application == null)
            {
                return Json(new { success = false, message = "الطلب غير موجود." });
            }

            bool isRejectedByDean = application.Status == "قبول أولي من رئيس الشعبة";

            if (application.Status == "بانتظار قرار")
            {
                var access = RequireRole("head");
                if (access != null) return access;
            }
            else if (isRejectedByDean)
            {
                var access = RequireRole("dean");
                if (access != null) return access;
            }
            else
            {
                return Forbid();
            }

            string rejectionStatus = isRejectedByDean ? "مرفوض من العميد" : "مرفوض";

            application.Status = rejectionStatus;

            _context.HousingApplications.Update(application);

            // تحديد نص الإشعار حسب وجود سبب الرفض
            string studentMessage;

            if (string.IsNullOrWhiteSpace(reason))
            {
                studentMessage = "تم رفض طلب السكن الخاص بكِ.";
            }
            else
            {
                studentMessage = $"عزيزتي الطالبة، تم رفض طلب السكن الخاص بك للفصل ({application.Semester}) للعام الدراسي ({application.AcademicYear}). السبب: {reason.Trim()}";
            }

            var studentNotification = new Notification
            {
                UserId = application.UserId,
                Message = studentMessage,
                CreatedAt = DateTime.Now
            };

            _context.Notifications.Add(studentNotification);

            if (isRejectedByDean)
            {
                var headUser = await _context.Users
                    .FirstOrDefaultAsync(u => u.Role.ToLower().Trim() == "head");

                if (headUser != null)
                {
                    var headNotification = new Notification
                    {
                        UserId = headUser.Id,
                        Message = $"تم رفض طلب السكن للطالبة ({application.FullName}) من قبل العميد.{(string.IsNullOrWhiteSpace(reason) ? "" : $" السبب: {reason.Trim()}")}",
                        CreatedAt = DateTime.Now
                    };

                    _context.Notifications.Add(headNotification);
                }
            }

            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "تم رفض الطلب بنجاح!" });
        }


        // --- صفحة التواصل مع الطالبة واستقبال UserId ---
        public IActionResult contact_student(int userId)
        {
            var access = RequireRole("head");
            if (access != null) return access;

            // التأكد أن المستخدم موجود وأن دوره طالبة
            bool isStudent = _context.Users.Any(u =>
                u.Id == userId &&
                u.Role != null &&
                u.Role.Trim().ToLower() == "student");

            if (!isStudent)
                return NotFound();

            ViewBag.TargetUserId = userId;
            return View();
        }

        // --- دالة إرسال الإشعار من رئيس الشعبة ---
        [HttpPost]
        public async Task<IActionResult> SendNotificationToStudent(int userId, string message)
        {
            var access = RequireRole("head");
            if (access != null) return access;

            if (string.IsNullOrWhiteSpace(message))
            {
                return Json(new { success = false, message = "نص الرسالة فارغ." });
            }

            // التأكد أن المستلم حساب طالبة موجود فعلًا
            bool isStudent = await _context.Users.AnyAsync(u =>
                u.Id == userId &&
                u.Role != null &&
                u.Role.Trim().ToLower() == "student");

            if (!isStudent)
            {
                return Json(new
                {
                    success = false,
                    message = "المستلم غير موجود أو ليس طالبة."
                });
            }

            var notification = new Notification
            {
                UserId = userId,
                Message = $"تم إرسال رسالة من رئيس الشعبة: {message.Trim()}",
                CreatedAt = DateTime.Now
            };

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "تم إرسال الإشعار بنجاح!" });
        }

        // --- صفحة التواصل مع العميد لرئيس الشعبة ---
        public IActionResult contact_dean()
        {
            var access = RequireRole("head");
            if (access != null) return access;

            return View();
        }

        // --- دالة إرسال الإشعار من رئيس الشعبة إلى العميد ---
        [HttpPost]
        public async Task<IActionResult> SendNotificationToDean(string message)
        {
            var access = RequireRole("head");
            if (access != null) return access;

            if (string.IsNullOrWhiteSpace(message))
            {
                return Json(new { success = false, message = "نص الرسالة فارغ." });
            }

            var deanUser = await _context.Users
                .FirstOrDefaultAsync(u => u.Role.ToLower().Trim() == "dean");

            if (deanUser == null)
            {
                return Json(new { success = false, message = "لم يتم العثور على حساب العميد." });
            }

            var notification = new Notification
            {
                UserId = deanUser.Id,
                Message = $"تم إرسال رسالة من رئيس الشعبة: {message}",
                CreatedAt = DateTime.Now
            };

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "تم إرسال الإشعار بنجاح!" });
        }

    


        public IActionResult confirm_acceptance()

        {
            var access = RequireAnyRole("head", "dean"); if (access != null) return access;
            return View();
        }

        public IActionResult confirm_rejection()
        {
            var access = RequireAnyRole("head", "dean"); if (access != null) return access;
            return View();
        }





        // --- صفحة عرض تفاصيل طلب السكن بناءً على معرف الطلب (id) ---
        public async Task<IActionResult> view_student_request(int id)
        {
            var access = RequireAnyRole("head", "dean"); if (access != null) return access;

            var application = await _context.HousingApplications
                .FirstOrDefaultAsync(h => h.Id == id);

            if (application == null)
            {
                return NotFound();
            }

            return View(application);
        }

        // --- صفحة إشعارات رئيس الشعبة ---
        public async Task<IActionResult> head_notifications()
        {
            var access = RequireRole("head");
            if (access != null) return access;

            int? userId = HttpContext.Session.GetInt32("UserId");
            

            var notifications = await _context.Notifications
.Where(n => n.UserId == userId)                
.OrderByDescending(n => n.CreatedAt)
                .ToListAsync();


            foreach (var n in notifications) n.IsRead = true;
            await _context.SaveChangesAsync();

            return View(notifications);
        }

        // --- صفحة إشعارات العميد ---
        public async Task<IActionResult> dean_notifications()
        {
            var access = RequireRole("dean");
            if (access != null) return access;

            int? userId = HttpContext.Session.GetInt32("UserId");
        

            var notifications = await _context.Notifications
.Where(n => n.UserId == userId)
.OrderByDescending(n => n.CreatedAt)
                .ToListAsync();


            foreach (var n in notifications) n.IsRead = true;
            await _context.SaveChangesAsync();

            return View(notifications);
        }


    }
}