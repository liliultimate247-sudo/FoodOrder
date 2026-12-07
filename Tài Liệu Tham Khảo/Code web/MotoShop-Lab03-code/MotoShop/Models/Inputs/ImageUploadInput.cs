using Microsoft.AspNetCore.Http;

namespace MotoShop.Models.Inputs
{
    // Input model for the upload form (enctype="multipart/form-data")
    public class ImageUploadInput
    {
        public int MotorbikeId { get; set; }

        // IFormFile: the uploaded file, bound from <input type="file" name="Image">
        public IFormFile? Image { get; set; }
    }
}
