namespace JREST.Services
{
    public class FileStorageService
    {
        private static readonly string[] AllowedExtensions = { ".pdf", ".jpg", ".jpeg", ".png" };
        private const long MaxFileSize = 5 * 1024 * 1024; // 5 MB

        private readonly string _folder;

        public FileStorageService(IWebHostEnvironment env)
        {
            // مجلد خارج wwwroot، يعني ما حد يقدر يفتح الملف بالرابط المباشر
            _folder = Path.Combine(env.ContentRootPath, "App_Data", "uploads");
            Directory.CreateDirectory(_folder);
        }

        // بترجع null إذا الملف سليم، أو رسالة الخطأ إذا في مشكلة
        public string? Validate(IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return "الملف فارغ.";

            if (file.Length > MaxFileSize)
                return "حجم الملف يجب ألا يتجاوز 5 ميغابايت.";

            string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
                return "نوع الملف غير مسموح. المسموح: PDF أو JPG أو PNG.";

            return null;
        }

        // بتحفظ الملف وبترجع اسمه الجديد بس (مش المسار الكامل)
        public async Task<string> SaveAsync(IFormFile file)
        {
            string ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            string storedName = Guid.NewGuid().ToString("N") + ext;

            using var stream = new FileStream(Path.Combine(_folder, storedName), FileMode.Create);
            await file.CopyToAsync(stream);

            return storedName;
        }

        public void Delete(string? storedName)
        {
            if (string.IsNullOrEmpty(storedName)) return;

            string path = Path.Combine(_folder, Path.GetFileName(storedName));
            if (File.Exists(path))
                File.Delete(path);
        }

        // بترجع المسار الكامل على القرص، أو null إذا الملف مش موجود
        public string? GetFullPath(string? storedName)
        {
            if (string.IsNullOrEmpty(storedName)) return null;

            string path = Path.Combine(_folder, Path.GetFileName(storedName));
            return File.Exists(path) ? path : null;
        }
    }
}