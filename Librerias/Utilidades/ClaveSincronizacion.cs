using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Security.Cryptography;
using System.Text;

namespace Librerias.Utilidades
{
    /// <summary>
    /// Protege las entradas que usa el sincronizador con Tango, que no tiene login.
    /// El pedido tiene que traer en el encabezado X-Clave-Sincronizacion la misma clave que la
    /// variable de entorno SINCRO_CLAVE. Si la variable falta o es corta, la entrada queda cerrada.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ClaveSincronizacionAttribute : Attribute, IResourceFilter
    {
        public const string Encabezado = "X-Clave-Sincronizacion";

        public void OnResourceExecuting(ResourceExecutingContext context)
        {
            var esperada = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["SINCRO_CLAVE"]?.Trim();
            if (string.IsNullOrEmpty(esperada) || esperada.Length < 32)
            {
                context.Result = new ObjectResult(new { message = "La sincronización no está configurada (falta SINCRO_CLAVE)." }) { StatusCode = 503 };
                return;
            }
            var recibida = context.HttpContext.Request.Headers[Encabezado].ToString();
            // Comparacion en tiempo constante, sobre el hash para no revelar el largo
            if (!CryptographicOperations.FixedTimeEquals(
                    SHA256.HashData(Encoding.UTF8.GetBytes(recibida)),
                    SHA256.HashData(Encoding.UTF8.GetBytes(esperada))))
                context.Result = new ObjectResult(new { message = "Clave de sincronización incorrecta." }) { StatusCode = 401 };
        }

        public void OnResourceExecuted(ResourceExecutedContext context) { }
    }
}
