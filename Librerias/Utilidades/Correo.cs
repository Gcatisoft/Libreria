using Microsoft.Extensions.Configuration;
using System;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;

namespace Librerias.Utilidades
{
    /// <summary>
    /// Envio de mails por SMTP. Se configura con variables de entorno:
    /// SMTP_HOST, SMTP_PORT (587), SMTP_USER, SMTP_PASS, SMTP_FROM (por defecto SMTP_USER)
    /// y SMTP_FROM_NOMBRE. Con Gmail: smtp.gmail.com, 587 y una "contraseña de aplicación".
    /// </summary>
    public static class Correo
    {
        private static string Valor(IConfiguration c, string clave, string porDefecto = null) =>
            string.IsNullOrWhiteSpace(c[clave]) ? porDefecto : c[clave].Trim();
        private static string Desde(IConfiguration c) => Valor(c, "SMTP_FROM", Valor(c, "SMTP_USER"));

        public static bool Configurado(IConfiguration c) => Valor(c, "SMTP_HOST") != null && Desde(c) != null;

        public static SmtpClient Cliente(IConfiguration c)
        {
            if (!Configurado(c))
                throw new InvalidOperationException("El envío de mails no está configurado (faltan SMTP_HOST y SMTP_USER).");
            var cli = new SmtpClient(c["SMTP_HOST"], int.TryParse(c["SMTP_PORT"], out var p) ? p : 587)
            {
                EnableSsl = !string.Equals(c["SMTP_SSL"], "false", StringComparison.OrdinalIgnoreCase),
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = 30000
            };
            if (!string.IsNullOrWhiteSpace(c["SMTP_USER"]))
                cli.Credentials = new NetworkCredential(c["SMTP_USER"], c["SMTP_PASS"]);
            return cli;
        }

        /// <param name="responderA">Mail de la docente: las familias le contestan a ella.</param>
        public static async Task EnviarAsync(SmtpClient cli, IConfiguration c, string para, string asunto, string html,
                                             string responderA = null, byte[] adjunto = null, string nombreAdjunto = null)
        {
            var desde = Desde(c);
            using var m = new MailMessage
            {
                From = new MailAddress(desde, Valor(c, "SMTP_FROM_NOMBRE", "Listas de útiles")),
                Subject = asunto,
                Body = html,
                IsBodyHtml = true
            };
            m.To.Add(para);
            if (!string.IsNullOrWhiteSpace(responderA) && ListaAlumnos.EmailValido(responderA))
                m.ReplyToList.Add(responderA);
            if (adjunto != null)
                m.Attachments.Add(new Attachment(new System.IO.MemoryStream(adjunto), nombreAdjunto ?? "lista.pdf", "application/pdf"));
            await cli.SendMailAsync(m);
        }
    }
}
