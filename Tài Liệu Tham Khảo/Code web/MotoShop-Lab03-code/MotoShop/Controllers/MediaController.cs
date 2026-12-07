using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using MotoShop.Data.Repositories;
using MotoShop.Models.Entities;
using MotoShop.Models.Inputs;

namespace MotoShop.Controllers
{
    public class MediaController : Controller
    {
        private const long MaxBytes = 2 * 1024 * 1024;              // 2 MB
        private static readonly string[] AllowedExtensions =
            new[] { ".jpg", ".jpeg", ".png", ".webp" };

        private readonly IMotorbikeRepository _motorbikes;
        private readonly IWebHostEnvironment _environment;  // gives the wwwroot path

        public MediaController(IMotorbikeRepository motorbikes,
                               IWebHostEnvironment environment)
        {
            _motorbikes = motorbikes;
            _environment = environment;
        }

        // GET /Media/Upload/3 -> the upload form for motorbike 3
        [HttpGet]
        public ActionResult Upload(int id)
        {
            Motorbike? bike = _motorbikes.GetById(id);
            if (bike == null)
            {
                return NotFound();
            }
            ViewData["BikeName"] = bike.Name;
            return View(new ImageUploadInput { MotorbikeId = id });
        }

        // POST /Media/Upload -> async: the thread is free while the file is written
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Upload(ImageUploadInput input,
            CancellationToken cancellationToken)    // cancelled if the user leaves
        {
            Motorbike? bike = _motorbikes.GetById(input.MotorbikeId);
            if (bike == null)
            {
                return NotFound();
            }
            ViewData["BikeName"] = bike.Name;       // needed if the form is shown again

            // Check the file in the controller before saving anything
            IFormFile? file = input.Image;
            if (file == null || file.Length == 0)
            {
                return UploadFailed(input, "Choose an image file.");
            }
            if (file.Length > MaxBytes)
            {
                return UploadFailed(input, "The image must be 2 MB or smaller.");
            }

            string extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(extension))
            {
                return UploadFailed(input,
                    "Only .jpg, .png or .webp files are allowed.");
            }

            // Never use the client's file name for the saved file: build our own
            string fileName = "motorbike-" + bike.Id + extension;
            string folder = Path.Combine(_environment.WebRootPath,
                                         "images", "motorbikes");
            Directory.CreateDirectory(folder);              // does nothing if it exists

            // System.IO.File, because File(...) inside a controller means FileResult
            string fullPath = Path.Combine(folder, fileName);
            using (FileStream stream = System.IO.File.Create(fullPath))
            {
                await file.CopyToAsync(stream, cancellationToken);
            }

            bike.ChangeImage("/images/motorbikes/" + fileName);    // update the Model
            TempData["Message"] = "The image was uploaded.";
            return RedirectToAction("Details", "Motorbike", new { id = bike.Id });
        }

        // GET /Media/Download/3 -> sends the stored image as a download
        public async Task<ActionResult> Download(int id,
            CancellationToken cancellationToken)
        {
            Motorbike? bike = _motorbikes.GetById(id);
            if (bike == null || bike.ImageUrl == null)
            {
                return NotFound();
            }

            string relative = bike.ImageUrl.TrimStart('/');
            string path = Path.Combine(_environment.WebRootPath, relative);
            if (!System.IO.File.Exists(path))
            {
                return NotFound();
            }

            // Choose the Content-Type (image/png, image/jpeg, ...) from the extension
            var types = new FileExtensionContentTypeProvider();
            string? contentType;
            if (!types.TryGetContentType(path, out contentType))
            {
                contentType = "application/octet-stream";
            }

            byte[] bytes =
                await System.IO.File.ReadAllBytesAsync(path, cancellationToken);
            return File(bytes, contentType, Path.GetFileName(path));
        }

        // Shows the form again with an error message
        private ActionResult UploadFailed(ImageUploadInput input, string message)
        {
            ViewData["Error"] = message;
            return View("Upload", input);
        }
    }
}
