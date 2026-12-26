using JREST.Data;
using Microsoft.AspNetCore.Mvc;
using JREST.Services;
using Microsoft.AspNetCore.StaticFiles;


namespace JREST.Controllers
{
    public partial class HomeController : BaseController
    {
        private readonly ILogger<HomeController> _logger;
        private readonly FileStorageService _files;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context, FileStorageService files) : base(context)
        {
            _logger = logger;
            _files = files;
        }

        public IActionResult Index()
        {
            return View("Login");
        }

        public IActionResult contact_us()
        {
            return View();
        }

        public IActionResult privacy_policy()
        {
            return View();
        }

        public IActionResult prices()
        {
            return View();
        }



        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public IActionResult Login(string username, string password)
        {
            var user = _context.Users
                .FirstOrDefault(x => x.Name == username && x.Password == password);

            if (user != null)
            {
                HttpContext.Session.SetString("UserRole", user.Role);
                HttpContext.Session.SetString("UserName", user.Name);
                HttpContext.Session.SetInt32("UserId", user.Id);

                if (user.Role == "student" || user.Role == "Student")
                {
                    return RedirectToAction("student_home_page", "Student");
                }
                else if (user.Role == "dean" || user.Role == "Dean")
                {
                    return RedirectToAction("dean_home_page", "Admin");
                }
                else if (user.Role == "head" || user.Role == "Head")
                {
                    return RedirectToAction("head_home_page", "Admin");
                }
            }

            ViewBag.Error = "اسم المستخدم أو كلمة المرور غير صحيحة!";
            return View();
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login", "Home");
        }

        [HttpGet]
        public IActionResult GetFile(int applicationId, string type)
        {
            var access = RequireAnyRole("head", "dean", "student");
            if (access != null) return access;

            var app = _context.HousingApplications.FirstOrDefault(h => h.Id == applicationId);
            if (app == null) return NotFound();

            // الطالبة بتشوف ملفات طلبها هي بس
            if (IsUserInRole("student"))
            {
                int? userId = HttpContext.Session.GetInt32("UserId");
                if (app.UserId != userId)
                    return StatusCode(403);
            }

            string? storedName = type switch
            {
                "health" => app.HealthCertificatePath,
                "family" => app.FamilyBookPath,
                "attorney" => app.PowerOfAttorneyPath,
                "guardian" => app.GuardianIdPath,
                _ => null
            };

            string? fullPath = _files.GetFullPath(storedName);
            if (fullPath == null) return NotFound();

            var provider = new FileExtensionContentTypeProvider();
            if (!provider.TryGetContentType(fullPath, out string? contentType))
                contentType = "application/octet-stream";

            return PhysicalFile(fullPath, contentType);
        }



    }
}