using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace Librerias.Utilidades
{
    /// <summary>
    /// Sube imagenes de articulos al bucket publico "articulos" de Supabase Storage.
    /// Usa SUPABASE_URL y SUPABASE_SECRET_KEY (solo del lado del servidor).
    /// </summary>
    public static class SupabaseStorage
    {
        public const string Bucket = "articulos";
        public const long TamanioMaximo = 5 * 1024 * 1024;
        private static readonly HttpClient http = new HttpClient();
        private static readonly string[] tiposPermitidos = { "image/png", "image/jpeg", "image/webp", "image/gif" };

        public static async Task<string> SubirImagenAsync(IConfiguration config, IFormFile archivo, string codigoArticulo)
        {
            var url = config["SUPABASE_URL"];
            var clave = config["SUPABASE_SECRET_KEY"];
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(clave))
                throw new InvalidOperationException("Falta configurar SUPABASE_URL y SUPABASE_SECRET_KEY para subir imagenes.");
            if (archivo == null || archivo.Length == 0)
                throw new InvalidOperationException("El archivo esta vacio.");
            if (archivo.Length > TamanioMaximo)
                throw new InvalidOperationException("La imagen supera los 5 MB.");
            if (Array.IndexOf(tiposPermitidos, archivo.ContentType) < 0)
                throw new InvalidOperationException("Formato no permitido. Usa JPG, PNG, WEBP o GIF.");

            var extension = Path.GetExtension(archivo.FileName).ToLowerInvariant();
            var codigoSeguro = string.Concat((codigoArticulo ?? "art").Split(Path.GetInvalidFileNameChars())).Replace(" ", "_");
            var ruta = $"{codigoSeguro}-{DateTime.UtcNow:yyyyMMddHHmmss}{extension}";

            using var contenido = new StreamContent(archivo.OpenReadStream());
            contenido.Headers.ContentType = new MediaTypeHeaderValue(archivo.ContentType);
            using var req = new HttpRequestMessage(HttpMethod.Post, $"{url.TrimEnd('/')}/storage/v1/object/{Bucket}/{Uri.EscapeDataString(ruta)}")
            {
                Content = contenido
            };
            req.Headers.Add("apikey", clave);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", clave);
            req.Headers.Add("x-upsert", "true");

            using var resp = await http.SendAsync(req);
            if (!resp.IsSuccessStatusCode)
            {
                var error = await resp.Content.ReadAsStringAsync();
                throw new InvalidOperationException($"Supabase rechazo la imagen ({(int)resp.StatusCode}): {error}");
            }
            return $"{url.TrimEnd('/')}/storage/v1/object/public/{Bucket}/{Uri.EscapeDataString(ruta)}";
        }
    }
}
