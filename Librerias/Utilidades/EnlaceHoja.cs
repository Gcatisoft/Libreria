using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using System;
using System.Text;

namespace Librerias.Utilidades
{
    /// <summary>
    /// Enlace publico a la hoja de UN alumno, para mandarlo a la familia por mail o WhatsApp.
    /// El token va firmado y cifrado (Data Protection): no se puede adivinar ni cambiar
    /// para ver la hoja de otro alumno u otro pedido. Lleva tambien el dibujo elegido.
    /// </summary>
    public static class EnlaceHoja
    {
        private const string Proposito = "Librerias.EnlaceHoja.v1";

        public static string Crear(IDataProtectionProvider dp, int pedidoId, int numero, string fondo)
        {
            if (fondo == null || fondo.Length != 2) fondo = "";
            var datos = Encoding.UTF8.GetBytes($"{pedidoId}|{numero}|{fondo}");
            return WebEncoders.Base64UrlEncode(dp.CreateProtector(Proposito).Protect(datos));
        }

        public static (int PedidoId, int Numero, string Fondo)? Leer(IDataProtectionProvider dp, string token)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length > 600) return null;
            try
            {
                var datos = dp.CreateProtector(Proposito).Unprotect(WebEncoders.Base64UrlDecode(token));
                var p = Encoding.UTF8.GetString(datos).Split('|');
                if (p.Length != 3 || !int.TryParse(p[0], out var id) || !int.TryParse(p[1], out var n)) return null;
                return (id, n, p[2]);
            }
            catch (Exception)
            {
                return null;   // token alterado, de otra instalacion o con claves rotadas
            }
        }
    }
}
