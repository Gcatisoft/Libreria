using ClosedXML.Excel;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Mail;
using System.Text;

namespace Librerias.Utilidades
{
    /// <summary>Alumno de una lista tal como lo carga la docente (o llega de la planilla).</summary>
    public class AlumnoDTO
    {
        public string Nombre { get; set; }
        public string Email { get; set; }
        public string Whatsapp { get; set; }
    }

    /// <summary>
    /// Lee y valida la lista de alumnos: planilla Excel (.xlsx), CSV o texto pegado.
    /// Columnas reconocidas por su titulo: nombre / alumno, apellido, mail / email / correo,
    /// whatsapp / celular / telefono. Sin titulos: nombre, y despues mail o telefono segun el contenido.
    /// </summary>
    public static class ListaAlumnos
    {
        public const int Maximo = 500;

        // ---------------- Importar ----------------
        public static List<AlumnoDTO> Importar(Stream archivo, string nombreArchivo)
        {
            var ext = Path.GetExtension(nombreArchivo ?? "").ToLowerInvariant();
            List<string[]> filas;
            if (ext == ".xlsx" || ext == ".xlsm")
            {
                using var wb = new XLWorkbook(archivo);
                var hoja = wb.Worksheets.First();
                var usado = hoja.RangeUsed();
                filas = usado == null ? new List<string[]>() : usado.Rows()
                    .Select(r => r.Cells().Select(c => c.GetFormattedString()?.Trim() ?? "").ToArray())
                    .ToList();
            }
            else if (ext == ".csv" || ext == ".txt" || ext == ".tsv")
            {
                using var sr = new StreamReader(archivo, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                filas = LeerTexto(sr.ReadToEnd());
            }
            else
            {
                throw new InvalidOperationException("Formato no reconocido. Usá una planilla Excel (.xlsx) o un archivo CSV.");
            }
            return DesdeFilas(filas);
        }

        /// <summary>Texto pegado desde Excel/Google Sheets (tabulado) o CSV (coma o punto y coma).</summary>
        public static List<string[]> LeerTexto(string texto)
        {
            var lineas = (texto ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
                .Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            if (lineas.Count == 0) return new List<string[]>();
            char sep = lineas.Any(l => l.Contains('\t')) ? '\t' : lineas.Any(l => l.Contains(';')) ? ';' : ',';
            return lineas.Select(l => l.Split(sep).Select(c => c.Trim().Trim('"').Trim()).ToArray()).ToList();
        }

        public static List<AlumnoDTO> DesdeFilas(List<string[]> filas)
        {
            var r = new List<AlumnoDTO>();
            if (filas.Count == 0) return r;

            int cNombre = -1, cApellido = -1, cMail = -1, cWsp = -1;
            var titulos = filas[0].Select(Normalizar).ToArray();
            for (int i = 0; i < titulos.Length; i++)
            {
                var t = titulos[i];
                // Un titulo no es un dato: "familia@gmail.com" o un telefono no cuentan como "mail" o "celular".
                if (t.Contains('@') || t.Count(char.IsDigit) >= 6) continue;
                if (cMail < 0 && (t.Contains("mail") || t.Contains("correo"))) cMail = i;
                else if (cWsp < 0 && (t.Contains("whats") || t.Contains("wsp") || t.Contains("celu") || t.Contains("telef") || t.Contains("movil"))) cWsp = i;
                else if (cApellido < 0 && t.Contains("apellido") && !t.Contains("nombre")) cApellido = i;
                else if (cNombre < 0 && (t.Contains("nombre") || t.Contains("alumno") || t.Contains("estudiante"))) cNombre = i;
            }
            bool conTitulos = cNombre >= 0 || cMail >= 0 || cWsp >= 0;
            if (conTitulos && cNombre < 0) cNombre = cApellido >= 0 ? cApellido : 0;

            foreach (var f in conTitulos ? filas.Skip(1) : filas)
            {
                string Celda(int i) => i >= 0 && i < f.Length ? f[i].Trim() : "";
                var a = new AlumnoDTO();
                if (conTitulos)
                {
                    a.Nombre = Celda(cNombre);
                    if (cApellido >= 0 && cApellido != cNombre) a.Nombre = $"{a.Nombre} {Celda(cApellido)}".Trim();
                    a.Email = Celda(cMail);
                    a.Whatsapp = Celda(cWsp);
                }
                else
                {
                    // Sin titulos: primera columna el nombre; el resto se reconoce por el contenido.
                    a.Nombre = Celda(0);
                    foreach (var c in f.Skip(1).Select(x => x.Trim()).Where(x => x.Length > 0))
                    {
                        if (c.Contains('@')) a.Email ??= c;
                        else if (c.Count(char.IsDigit) >= 6) a.Whatsapp ??= c;
                    }
                }
                if (!string.IsNullOrWhiteSpace(a.Nombre) || !string.IsNullOrWhiteSpace(a.Email) || !string.IsNullOrWhiteSpace(a.Whatsapp))
                    r.Add(a);
                if (r.Count > Maximo) break;
            }
            return r;
        }

        private static string Normalizar(string s) =>
            string.Concat((s ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));

        // ---------------- Validar ----------------
        /// <summary>Limpia la lista y devuelve los errores encontrados (vacia si esta todo bien).</summary>
        public static List<string> Validar(List<AlumnoDTO> alumnos)
        {
            var errores = new List<string>();
            if (alumnos.Count > Maximo) errores.Add($"La lista no puede tener más de {Maximo} alumnos.");
            for (int i = 0; i < alumnos.Count && errores.Count < 10; i++)
            {
                var a = alumnos[i];
                a.Nombre = (a.Nombre ?? "").Trim();
                a.Email = string.IsNullOrWhiteSpace(a.Email) ? null : a.Email.Trim();
                a.Whatsapp = string.IsNullOrWhiteSpace(a.Whatsapp) ? null : a.Whatsapp.Trim();
                var fila = $"Alumno {i + 1}";
                if (a.Nombre.Length == 0) errores.Add($"{fila}: falta el nombre.");
                else if (a.Nombre.Length > 150) errores.Add($"{fila}: el nombre es demasiado largo.");
                if (a.Email != null && !EmailValido(a.Email)) errores.Add($"{fila} ({a.Nombre}): el mail \"{a.Email}\" no es válido.");
                if (a.Whatsapp != null)
                {
                    var n = NumeroWhatsapp(a.Whatsapp);
                    if (n == null) errores.Add($"{fila} ({a.Nombre}): el WhatsApp \"{a.Whatsapp}\" no es válido. Cargalo con código de área, por ejemplo 11 2345 6789.");
                    else a.Whatsapp = a.Whatsapp.Length > 30 ? n : a.Whatsapp;
                }
            }
            return errores;
        }

        public static bool EmailValido(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || email.Length > 150 || email.Contains(' ')) return false;
            try { return new MailAddress(email).Address == email; }
            catch (FormatException) { return false; }
        }

        /// <summary>
        /// Numero en formato internacional para wa.me (solo digitos). Si no trae codigo de pais
        /// se toma Argentina: 54 + 9 + codigo de area + numero (sin el 0 ni el 15).
        /// </summary>
        public static string NumeroWhatsapp(string tel)
        {
            if (string.IsNullOrWhiteSpace(tel)) return null;
            var t = tel.Trim();
            bool internacional = t.StartsWith("+") || t.StartsWith("00");
            var d = new string(t.Where(char.IsDigit).ToArray());
            if (t.StartsWith("00")) d = d[2..];
            if (internacional || (d.StartsWith("54") && d.Length >= 12))
            {
                // Argentina: los celulares van con 9 despues del 54.
                if (d.StartsWith("54") && !d.StartsWith("549") && d.Length == 12) d = "549" + d[2..];
                return d.Length is >= 10 and <= 15 ? d : null;
            }
            if (d.StartsWith("0")) d = d[1..];
            // "11 15 2345 6789" -> se quita el 15 que va despues del codigo de area.
            if (d.Length == 12)
                foreach (var area in new[] { 2, 3, 4 })
                    if (d.Substring(area, 2) == "15") { d = d.Remove(area, 2); break; }
            return d.Length == 10 ? "549" + d : null;
        }

        /// <summary>Planilla modelo para completar.</summary>
        public static byte[] Plantilla()
        {
            using var wb = new XLWorkbook();
            var ws = wb.AddWorksheet("Alumnos");
            ws.Cell(1, 1).Value = "Nombre y apellido";
            ws.Cell(1, 2).Value = "Mail";
            ws.Cell(1, 3).Value = "WhatsApp";
            ws.Cell(2, 1).Value = "Martina Gómez";
            ws.Cell(2, 2).Value = "familia.gomez@gmail.com";
            ws.Cell(2, 3).Value = "11 2345 6789";
            ws.Cell(3, 1).Value = "Joaquín Pérez";
            ws.Cell(3, 3).Value = "351 456 7890";
            var tit = ws.Range(1, 1, 1, 3);
            tit.Style.Font.Bold = true;
            tit.Style.Fill.BackgroundColor = XLColor.FromHtml("#f08a24");
            tit.Style.Font.FontColor = XLColor.White;
            ws.Column(3).Style.NumberFormat.Format = "@";
            ws.Columns(1, 3).Width = 32;
            var ayuda = wb.AddWorksheet("Cómo completarla");
            ayuda.Cell(1, 1).Value = "Una fila por alumno en la hoja \"Alumnos\", en el orden que quieras para las hojas.";
            ayuda.Cell(2, 1).Value = "Borrá los dos ejemplos y escribí tus alumnos.";
            ayuda.Cell(3, 1).Value = "El mail y el WhatsApp de la familia son opcionales. El WhatsApp va con código de área (ej: 11 2345 6789).";
            ayuda.Column(1).Width = 100;
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }
    }
}
