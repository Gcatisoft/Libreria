using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using Librerias.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;

namespace Librerias.API
{
    public partial class ResponseS3
    {
        public bool success;
        public string key;
        public string url;
    }

    // Las imagenes nuevas se suben a Supabase Storage (api/articulos/imagen).
    // Esto queda solo por compatibilidad con el bucket S3 anterior.
    [Route("api/[controller]")]
    [Authorize(Policy = "Admin")]
    [ApiController]
    public class TablasController : ControllerBase
    {
        private readonly LibreriasContext _context;

        public TablasController(LibreriasContext context)
        {
            _context = context;
        }

        [HttpGet("getPreSignerURL")]
        public string getPreSignerURL(string filename, string carpeta, string ContentType)
        {
            ResponseS3 response = new ResponseS3();
            var Bucket = "multidealerfiles";
            try
            {
                using var client = new AmazonS3Client(RegionEndpoint.SAEast1);
                AWSConfigsS3.UseSignatureVersion4 = true;
                var req = new GetPreSignedUrlRequest
                {
                    BucketName = Bucket,
                    Key = carpeta + filename,
                    Expires = DateTime.Now.AddHours(24),
                    Verb = HttpVerb.PUT
                };
                response.key = carpeta + filename;
                response.url = client.GetPreSignedURL(req);
            }
            catch (Exception e)
            {
                Console.WriteLine("Error al generar la URL de S3: {0}", e.Message);
            }
            return response.url;
        }
    }
}
