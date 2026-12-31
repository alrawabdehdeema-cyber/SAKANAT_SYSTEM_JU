using JREST.Data;
using JREST.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace JREST.Controllers
{

    //حتوي _context والـ helpers، وكل الكنترولرز يورثوا منه
    public abstract class BaseController : Controller
    {
        protected readonly ApplicationDbContext _context;

        protected BaseController(ApplicationDbContext context)
        {
            _context = context;
        }
        //تتأكد أن هناك دورًا محفوظًا في Session.

        protected bool IsUserInRole(string role)
        {
            string? userRole = HttpContext.Session.GetString("UserRole");

            return !string.IsNullOrEmpty(userRole) &&
                   userRole.Trim().Equals(role, StringComparison.OrdinalIgnoreCase);
        }

        //هاي مثل حارس على الباب بسأل سؤالين:

        //مسجلة دخول؟ إذا لأ، روحي على الدخول.
        // دورك مسموح؟ إذا لأ، كمان على الدخول.
        //وإذا return null، معناها ما في مشكلة، تفضلي.
        protected IActionResult? RequireRole(string role)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
            {
                return RedirectToAction("Login", "Home");
            }

            if (!IsUserInRole(role))
            {
                return RedirectToAction("Login", "Home");
            }

            return null;
        }


        //هي نفس RequireRole، بس الحارس معه قائمة أدوار مسموحة بدل دور واحد.

        protected IActionResult? RequireAnyRole(params string[] roles)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");

            if (userId == null)
                return RedirectToAction("Login", "Home");

            if (!roles.Any(r => IsUserInRole(r)))
                return RedirectToAction("Login", "Home");// اذا مافي ولا  دور واحد من القائمة بطابق دورك بيرجعك ع اللوج ان

            return null;
        }

        //helpers 

        protected string GetCurrentSemester()
        {
           
            int month = DateTime.Now.Month;
            if (month >= 9 || month == 1) return "الأول";
            else if (month >= 2 && month <= 6) return "الثاني";
            else return "الصيفي";
        }

        protected string GetCurrentAcademicYear()
        {
            int year = DateTime.Now.Year;
            int month = DateTime.Now.Month;
            return month >= 9 ? $"{year}/{year + 1}" : $"{year - 1}/{year}";
        }

        
        protected HousingApplication? GetActiveApplication(int userId)
        {
            return _context.HousingApplications
                .Where(h => h.UserId == userId && (h.Status == "قيد التعبئة" || h.Status == "بانتظار قرار"))
                .OrderByDescending(h => h.Id)
                .FirstOrDefault();
        }


        protected static string StepAction(int step) =>
        step == 1 ? "housing_form" : $"housing_form_step{step}";


        //وظيفتها سؤال واحد: "مسموح تفتحي هاي الخطوة، ولا لسا بكير؟"

       // القاعدة: بتقدري تفتحي أي خطوة خلصتيها، واللي بعدها مباشرة بس.
        protected IActionResult? EnforceStep(HousingApplication app, int step, bool isNew)
        {
            ViewBag.CompletedStep = app.CompletedStep;
            if (step > app.CompletedStep + 1)
                return RedirectToAction(StepAction(app.CompletedStep + 1), "Form", new { isNew });
            return null;
        }

        // تحديث آخر خطوة مكتملة دون الرجوع إلى خطوة أقدم
        protected void MarkStepCompleted(HousingApplication app, int step)
        {
            if (app.CompletedStep < step)
            {
                app.CompletedStep = step;
            }
        }

        public override void OnActionExecuting(ActionExecutingContext context)
        {
            Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
            Response.Headers["Pragma"] = "no-cache";
            Response.Headers["Expires"] = "0";

            base.OnActionExecuting(context);
        }





    }

}