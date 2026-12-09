using Librerias.Models;
using Librerias.Utilidades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Linq;
using System.Threading.Tasks;

namespace Librerias.API
{
    /// <summary>
    /// Hoja de un alumno para la familia, sin iniciar sesion: /hoja/{token}.
    /// El token (ver EnlaceHoja) solo abre la hoja de ese alumno; no muestra precios ni otros datos.
    /// </summary>
    [AllowAnonymous]
    [ApiController]
    public class HojaController : ControllerBase
    {
        private readonly LibreriasContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _config;
        private readonly IDataProtectionProvider _dp;

        public HojaController(LibreriasContext context, IWebHostEnvironment env, IConfiguration config, IDataProtectionProvider dp)
        {
            _context = context;
            _env = env;
            _config = config;
            _dp = dp;
        }

        [HttpGet("hoja/{token}")]
        public async Task<IActionResult> Ver(string token, bool descargar = false)
        {
            var t = EnlaceHoja.Leer(_dp, token);
            if (t == null) return NotFound("El enlace no es válido. Pedile a la docente que te lo envíe de nuevo.");
            var (pedidoId, numero, fondo) = t.Value;

            var pedido = await _context.Pedido.Include(p => p.Usuarios).AsNoTracking().FirstOrDefaultAsync(p => p.Id == pedidoId);
            if (pedido == null || numero < 1 || numero > pedido.CantidadAlumnos)
                return NotFound("Esta lista ya no está disponible.");

            var (pdf, archivo) = await PedidoPdf.GenerarAsync(_context, pedido, new OpcionesPdf
            {
                Alumno = numero,
                Resumen = false,
                Hojas = fondo.Length == 2 ? string.Join(",", Enumerable.Repeat("", numero - 1).Append(fondo)) : null,
                LogoEscuela = await SupabaseStorage.DescargarAsync(_config, pedido.LogoEscuela)
            }, _env.WebRootPath);

            Response.Headers["Cache-Control"] = "private, max-age=300";
            Response.Headers["X-Robots-Tag"] = "noindex";
            if (descargar) return File(pdf, "application/pdf", archivo);
            Response.Headers["Content-Disposition"] = $"inline; filename=\"{archivo}\"";
            return File(pdf, "application/pdf");
        }
    }
}
