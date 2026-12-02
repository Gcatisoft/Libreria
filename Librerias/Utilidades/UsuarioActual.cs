using System;
using System.Linq;
using System.Security.Claims;

namespace Librerias.Utilidades
{
    /// <summary>Lectura de los claims que guarda el login.</summary>
    public static class UsuarioActual
    {
        public static bool EsAdmin(this ClaimsPrincipal user)
        {
            var valor = user?.Claims.FirstOrDefault(c => c.Type == "Admin")?.Value;
            return string.Equals(valor, "true", StringComparison.OrdinalIgnoreCase);
        }

        public static int IdUsuario(this ClaimsPrincipal user)
        {
            var valor = user?.Claims.FirstOrDefault(c => c.Type == "IdUsuario")?.Value;
            return int.TryParse(valor, out var id) ? id : 0;
        }

        public static string Email(this ClaimsPrincipal user)
            => user?.Claims.FirstOrDefault(c => c.Type == "Mail")?.Value ?? "";

        public static string NombreVisible(this ClaimsPrincipal user)
        {
            var nombre = user?.Claims.FirstOrDefault(c => c.Type == "NombreCompleto")?.Value;
            return string.IsNullOrWhiteSpace(nombre) ? user.Email() : nombre;
        }

        public static string Iniciales(this ClaimsPrincipal user)
        {
            var partes = user.NombreVisible().Split(new[] { ' ', '@', '.' }, StringSplitOptions.RemoveEmptyEntries);
            if (partes.Length == 0) return "?";
            var ini = partes[0].Substring(0, 1) + (partes.Length > 1 ? partes[1].Substring(0, 1) : "");
            return ini.ToUpperInvariant();
        }
    }
}
