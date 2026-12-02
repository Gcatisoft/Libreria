using Librerias.Models;
using Librerias.Utilidades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;

namespace Librerias.API
{
    [Route("api/[controller]")]
    [Authorize]
    [ApiController]
    public class UsuariosController : ControllerBase
    {
        private readonly LibreriasContext _context;

        public UsuariosController(LibreriasContext context)
        {
            _context = context;
        }

        [HttpGet("validarUsuarioExistente/{usuario}")]
        [Authorize(Policy = "Admin")]
        public bool ValidarUsuarioExistente(string usuario)
        {
            return _context.Usuarios.Any(ar => ar.Email.ToLower() == usuario.ToLower());
        }

        public class CambioClave
        {
            public string Actual { get; set; }
            public string Nueva { get; set; }
        }

        /// <summary>El usuario logueado cambia su propia clave.</summary>
        [HttpPost("cambiarClave")]
        public async Task<IActionResult> CambiarClave([FromBody] CambioClave datos)
        {
            if (datos == null || string.IsNullOrEmpty(datos.Actual) || string.IsNullOrEmpty(datos.Nueva))
                return BadRequest(new { message = "Completá la clave actual y la nueva." });
            if (datos.Nueva.Length < 6)
                return BadRequest(new { message = "La nueva clave debe tener al menos 6 caracteres." });

            var usu = await _context.Usuarios.FirstOrDefaultAsync(m => m.Id == User.IdUsuario());
            if (usu == null) return Unauthorized();
            if (usu.Clave != Pages.LoginModel.EncodePasswordToBase64(datos.Actual))
                return BadRequest(new { message = "La clave actual no es correcta." });

            usu.Clave = Pages.LoginModel.EncodePasswordToBase64(datos.Nueva);
            await _context.SaveChangesAsync();
            return Ok(new { status = true, message = "Clave modificada con éxito" });
        }
    }
}
