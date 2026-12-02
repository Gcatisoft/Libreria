using Librerias.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Librerias.Utilidades
{
    /// <summary>Opciones del PDF. Fondo 0 = variados (rota los 5 disenos); 1 a 5 = uno fijo.</summary>
    public class OpcionesPdf
    {
        public int? Nenes { get; set; }
        public int FondoNene { get; set; }
        public int FondoNena { get; set; }
        public bool Resumen { get; set; } = true;
        public int? Alumno { get; set; }

        /// <summary>
        /// Fondo elegido hoja por hoja, en orden de alumno y separado por comas: "e3,a1,e5,...".
        /// "e" = nene, "a" = nena; el numero (1 a 5) es el diseno. Si falta o es invalido
        /// para un alumno, se usa el reparto general (Nenes, FondoNene, FondoNena).
        /// </summary>
        public string Hojas { get; set; }

        /// <summary>Interpreta <see cref="Hojas"/>: alumno (1..n) -> (es nene, fondo 1..5).</summary>
        public Dictionary<int, (bool EsNene, int Fondo)> HojasElegidas()
        {
            var r = new Dictionary<int, (bool, int)>();
            if (string.IsNullOrWhiteSpace(Hojas)) return r;
            var partes = Hojas.Split(',');
            for (int i = 0; i < partes.Length && i < 1000; i++)
            {
                var t = partes[i].Trim().ToLowerInvariant();
                if (t.Length != 2 || (t[0] != 'e' && t[0] != 'a') || t[1] < '1' || t[1] > '5') continue;
                r[i + 1] = (t[0] == 'e', t[1] - '0');
            }
            return r;
        }
    }

    /// <summary>Genera el PDF del pedido: resumen + una hoja por alumno con fondo de nene o nena.</summary>
    public static class PedidoPdf
    {
        private static readonly CultureInfo Ar = new("es-AR");
        private static readonly ConcurrentDictionary<string, string> cacheSvg = new();
        private static byte[] logo;

        public static readonly Dictionary<string, (string Nombre, string Color)> Fondos = new()
        {
            ["nene-1"] = ("Espacio", "#2563eb"),
            ["nene-2"] = ("Dinosaurios", "#15803d"),
            ["nene-3"] = ("Fútbol", "#047857"),
            ["nene-4"] = ("Autos", "#0369a1"),
            ["nene-5"] = ("Súper héroe", "#c2410c"),
            ["nena-1"] = ("Mariposas y flores", "#db2777"),
            ["nena-2"] = ("Arcoíris", "#7c3aed"),
            ["nena-3"] = ("Corazones", "#e11d48"),
            ["nena-4"] = ("Estrellas y lunas", "#6d28d9"),
            ["nena-5"] = ("Princesa", "#c026d3"),
        };

        private record Linea(string Codigo, string Descripcion, int Cantidad, decimal Precio)
        {
            public decimal Subtotal => Cantidad * Precio;
        }

        private record Hoja(int Numero, bool EsNene, string Fondo, List<Linea> Lineas)
        {
            public decimal Total => Lineas.Sum(l => l.Subtotal);
        }

        /// <summary>Nene o nena para el alumno n (1..total).</summary>
        public static bool EsNene(int n, int? nenes) => nenes.HasValue ? n <= nenes.Value : n % 2 == 1;

        private static string M(decimal v) => v.ToString("C2", Ar);

        public static async Task<(byte[] Pdf, string Archivo)> GenerarAsync(LibreriasContext ctx, Pedido p, OpcionesPdf op, string webRoot)
        {
            var (doc, archivo) = await ArmarAsync(ctx, p, op, webRoot);
            return (doc.GeneratePdf(), archivo);
        }

        /// <summary>Arma el documento sin generarlo (sirve para vistas previas y pruebas).</summary>
        public static async Task<(IDocument Documento, string Archivo)> ArmarAsync(LibreriasContext ctx, Pedido p, OpcionesPdf op, string webRoot)
        {
            logo ??= File.ReadAllBytes(Path.Combine(webRoot, "image", "logo-delnorte.webp"));
            string Svg(string clave) => cacheSvg.GetOrAdd(clave, k => File.ReadAllText(Path.Combine(webRoot, "fondos", k + ".svg")));

            var docente = p.Usuarios == null ? "" : $"{p.Usuarios.Nombre} {p.Usuarios.Apellido}".Trim();
            var nenes = op.Nenes ?? p.CantidadNenes;
            if (nenes.HasValue) nenes = Math.Clamp(nenes.Value, 0, p.CantidadAlumnos);

            var nombres = await (from d in ctx.PedidoDetalles
                                 where d.IdPedido == p.Id
                                 join a in ctx.Articulos on d.CodigoArticulo equals a.Codigo
                                 select new { a.Codigo, a.Descripcion })
                                .Distinct()
                                .ToDictionaryAsync(x => x.Codigo, x => x.Descripcion);
            string Nombre(string c) => nombres.TryGetValue(c, out var n) ? n : c;

            var detalle = (await ctx.PedidoDetalles.Where(d => d.IdPedido == p.Id).ToListAsync())
                .Select(d => new Linea(d.CodigoArticulo, Nombre(d.CodigoArticulo), d.Cantidad, d.Precio))
                .OrderBy(l => l.Descripcion).ToList();

            var q = ctx.PedidoAlumnos.Where(a => a.IdPedido == p.Id);
            if (op.Alumno.HasValue) q = q.Where(a => a.NumeroAlumno == op.Alumno.Value);
            var grupos = (await q.ToListAsync()).GroupBy(a => a.NumeroAlumno).OrderBy(g => g.Key).ToList();

            // Fondos: se reparten por orden dentro de cada grupo para que salgan variados,
            // salvo las hojas que la docente eligio una por una.
            var elegidas = op.HojasElegidas();
            var hojas = new List<Hoja>();
            foreach (var g in grupos)
            {
                bool nene;
                int indice;
                if (elegidas.TryGetValue(g.Key, out var e))
                {
                    (nene, indice) = e;
                }
                else
                {
                    nene = EsNene(g.Key, nenes);
                    int posicion = Enumerable.Range(1, g.Key - 1).Count(n => EsNene(n, nenes) == nene);
                    int fijo = nene ? op.FondoNene : op.FondoNena;
                    indice = fijo is >= 1 and <= 5 ? fijo : posicion % 5 + 1;
                }
                var lineas = g.Select(a => new Linea(a.CodigoArticulo, Nombre(a.CodigoArticulo), a.Cantidad, a.Precio))
                              .OrderBy(l => l.Descripcion).ToList();
                hojas.Add(new Hoja(g.Key, nene, (nene ? "nene-" : "nena-") + indice, lineas));
            }

            // Si se eligio hoja por hoja, el resumen cuenta los nenes reales.
            if (elegidas.Count > 0 && !op.Alumno.HasValue && hojas.Count == p.CantidadAlumnos)
                nenes = hojas.Count(h => h.EsNene);

            var doc = Document.Create(container =>
            {
                if (op.Resumen && !op.Alumno.HasValue)
                    container.Page(page => PaginaResumen(page, p, docente, detalle, hojas, nenes));

                foreach (var h in hojas)
                    container.Page(page => PaginaAlumno(page, p, docente, h, Svg(h.Fondo), Fondos[h.Fondo].Color));
            });
            doc.WithMetadata(new DocumentMetadata { Title = p.NombreLista, Author = "Del Norte - Librerías y Jugueterías", Creator = "Listas escolares" });

            var sinAcentos = string.Concat((p.NombreLista ?? "pedido").Normalize(System.Text.NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
            var nombreArchivo = new string(sinAcentos.Select(c => (c < 128 && char.IsLetterOrDigit(c)) ? c : '-').ToArray()).Trim('-');
            if (nombreArchivo.Length > 50) nombreArchivo = nombreArchivo[..50];
            var archivo = op.Alumno.HasValue ? $"Pedido-{p.Id}-alumno-{op.Alumno}.pdf" : $"Pedido-{p.Id}-{nombreArchivo}.pdf";
            return (doc, archivo);
        }

        // ---------------- Hoja de cada alumno ----------------
        private static void PaginaAlumno(PageDescriptor page, Pedido p, string docente, Hoja h, string svg, string color)
        {
            page.Size(PageSizes.A4);
            page.Margin(0);
            page.DefaultTextStyle(t => t.FontSize(10).FontColor("#1f2937"));
            page.Background().Svg(svg);

            page.Content().PaddingTop(19, Unit.Millimetre).PaddingHorizontal(22, Unit.Millimetre).PaddingBottom(4, Unit.Millimetre).Column(col =>
            {
                // Encabezado (dentro de la onda de color del fondo)
                col.Item().Height(38, Unit.Millimetre).PaddingBottom(5, Unit.Millimetre).Row(row =>
                {
                    row.ConstantItem(30, Unit.Millimetre).AlignMiddle().Width(30, Unit.Millimetre).Height(30, Unit.Millimetre)
                        .CornerRadius(15, Unit.Millimetre).Image(logo).FitArea();
                    row.RelativeItem().PaddingLeft(4, Unit.Millimetre).AlignMiddle().Column(c =>
                    {
                        c.Item().Text("Mi lista de útiles").FontSize(24).Bold().FontColor(color);
                        c.Item().Text(p.NombreLista).FontSize(11).SemiBold().FontColor("#4b5563");
                    });
                    row.ConstantItem(34, Unit.Millimetre).AlignMiddle().AlignRight()
                        .Background(color).CornerRadius(8).PaddingVertical(5).PaddingHorizontal(8)
                        .Column(c =>
                        {
                            c.Item().AlignCenter().Text(h.EsNene ? "NENE" : "NENA").FontSize(7).Bold().FontColor(Colors.White).LetterSpacing(0.1f);
                            c.Item().AlignCenter().Text($"N° {h.Numero}").FontSize(16).Bold().FontColor(Colors.White);
                        });
                });

                col.Item().PaddingTop(1, Unit.Millimetre).Row(row =>
                {
                    void Dato(string titulo, string valor) => row.RelativeItem().Column(c =>
                    {
                        c.Item().Text(titulo.ToUpper()).FontSize(7).Bold().FontColor("#6b7280").LetterSpacing(0.05f);
                        c.Item().Text(string.IsNullOrWhiteSpace(valor) ? "—" : valor).FontSize(10).SemiBold();
                    });
                    Dato("Escuela", p.NombreEscuela);
                    Dato("Salita / grado", p.NombreSalita);
                    Dato("Docente", docente);
                });

                col.Item().PaddingTop(5, Unit.Millimetre).Row(row =>
                {
                    row.AutoItem().AlignBottom().Text("Nombre:").FontSize(11).Bold().FontColor(color);
                    row.RelativeItem().PaddingLeft(3).BorderBottom(1).BorderColor("#9ca3af").Height(16);
                });

                col.Item().PaddingTop(6, Unit.Millimetre).Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(22);
                        c.ConstantColumn(34);
                        c.RelativeColumn();
                        c.ConstantColumn(62);
                        c.ConstantColumn(66);
                    });
                    table.Header(hd =>
                    {
                        IContainer Celda(IContainer c) => c.Background(color).PaddingVertical(5).PaddingHorizontal(4);
                        hd.Cell().Element(Celda).Text("");
                        hd.Cell().Element(Celda).AlignCenter().Text("CANT.").FontSize(8).Bold().FontColor(Colors.White);
                        hd.Cell().Element(Celda).Text("ARTÍCULO").FontSize(8).Bold().FontColor(Colors.White);
                        hd.Cell().Element(Celda).AlignRight().Text("PRECIO").FontSize(8).Bold().FontColor(Colors.White);
                        hd.Cell().Element(Celda).AlignRight().Text("SUBTOTAL").FontSize(8).Bold().FontColor(Colors.White);
                    });
                    int i = 0;
                    foreach (var l in h.Lineas)
                    {
                        var fondo = i++ % 2 == 0 ? "#ffffff" : "#f6f7f9";
                        IContainer Celda(IContainer c) => c.Background(fondo).BorderBottom(0.5f).BorderColor("#e5e7eb").PaddingVertical(4).PaddingHorizontal(4);
                        table.Cell().Element(Celda).AlignMiddle().AlignCenter().Width(9).Height(9).Border(1).BorderColor("#9ca3af");
                        table.Cell().Element(Celda).AlignCenter().Text(l.Cantidad.ToString()).Bold();
                        table.Cell().Element(Celda).Text(l.Descripcion);
                        table.Cell().Element(Celda).AlignRight().Text(M(l.Precio)).FontColor("#4b5563");
                        table.Cell().Element(Celda).AlignRight().Text(M(l.Subtotal)).SemiBold();
                    }
                });

                col.Item().PaddingTop(5, Unit.Millimetre).AlignRight().Background(color).CornerRadius(8)
                    .PaddingVertical(6).PaddingHorizontal(12).Row(row =>
                    {
                        row.AutoItem().AlignMiddle().PaddingRight(10).Text("TOTAL A ABONAR").FontSize(9).Bold().FontColor(Colors.White);
                        row.AutoItem().AlignMiddle().Text(M(h.Total)).FontSize(16).Bold().FontColor(Colors.White);
                    });
            });

            page.Footer().PaddingBottom(21, Unit.Millimetre).PaddingHorizontal(30, Unit.Millimetre).AlignCenter().Column(c =>
            {
                c.Item().AlignCenter().Text("Del Norte · Librerías y Jugueterías").FontSize(8).Bold().FontColor(color);
                c.Item().AlignCenter().Text(t =>
                {
                    t.Span($"«Somos parte de tu equipo» · Pedido #{p.Id} · ").FontSize(7).FontColor("#6b7280");
                    t.CurrentPageNumber().FontSize(7).FontColor("#6b7280");
                });
            });
        }

        // ---------------- Resumen general (para la docente y la librería) ----------------
        private static void PaginaResumen(PageDescriptor page, Pedido p, string docente, List<Linea> detalle, List<Hoja> hojas, int? nenes)
        {
            const string naranja = "#f08a24";
            page.Size(PageSizes.A4);
            page.Margin(16, Unit.Millimetre);
            page.DefaultTextStyle(t => t.FontSize(9.5f).FontColor("#1f2937"));

            page.Header().PaddingBottom(4, Unit.Millimetre).Row(row =>
            {
                row.ConstantItem(24, Unit.Millimetre).Width(24, Unit.Millimetre).Height(24, Unit.Millimetre)
                    .CornerRadius(12, Unit.Millimetre).Image(logo).FitArea();
                row.RelativeItem().PaddingLeft(4, Unit.Millimetre).AlignMiddle().Column(c =>
                {
                    c.Item().Text("Resumen del pedido").FontSize(20).Bold();
                    c.Item().Text(p.NombreLista).FontSize(11).SemiBold().FontColor(naranja);
                });
                row.ConstantItem(40, Unit.Millimetre).AlignMiddle().AlignRight().Column(c =>
                {
                    c.Item().AlignRight().Text($"Pedido #{p.Id}").Bold();
                    c.Item().AlignRight().Text(p.Fecha.ToString("dd/MM/yyyy")).FontColor("#6b7280");
                });
            });

            page.Content().Column(col =>
            {
                col.Item().LineHorizontal(2).LineColor(naranja);
                col.Item().PaddingVertical(4, Unit.Millimetre).Table(t =>
                {
                    t.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); });
                    void Dato(string titulo, string valor) => t.Cell().PaddingBottom(6).Column(c =>
                    {
                        c.Item().Text(titulo.ToUpper()).FontSize(7).Bold().FontColor("#6b7280");
                        c.Item().Text(string.IsNullOrWhiteSpace(valor) ? "—" : valor).SemiBold();
                    });
                    Dato("Escuela", p.NombreEscuela);
                    Dato("Salita / grado", p.NombreSalita);
                    Dato("Docente", docente);
                    Dato("Alumnos", p.CantidadAlumnos.ToString());
                    Dato("Nenes / nenas", nenes.HasValue ? $"{nenes} nenes · {p.CantidadAlumnos - nenes} nenas" : "Sin indicar");
                    Dato("Promedio por alumno", M(p.CantidadAlumnos > 0 ? p.ImporteTotal / p.CantidadAlumnos : 0));
                });

                if (!string.IsNullOrWhiteSpace(p.Observaciones))
                    col.Item().PaddingBottom(4, Unit.Millimetre).Background("#fff5eb").Padding(8).Text(t =>
                    {
                        t.Span("Observaciones: ").Bold();
                        t.Span(p.Observaciones);
                    });

                col.Item().PaddingBottom(2).Text("Artículos del pedido").FontSize(12).Bold();
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c => { c.ConstantColumn(40); c.RelativeColumn(); c.ConstantColumn(70); c.ConstantColumn(75); });
                    table.Header(hd =>
                    {
                        IContainer C(IContainer c) => c.Background("#1f2937").PaddingVertical(5).PaddingHorizontal(4);
                        hd.Cell().Element(C).AlignCenter().Text("CANT.").FontSize(8).Bold().FontColor(Colors.White);
                        hd.Cell().Element(C).Text("ARTÍCULO").FontSize(8).Bold().FontColor(Colors.White);
                        hd.Cell().Element(C).AlignRight().Text("PRECIO").FontSize(8).Bold().FontColor(Colors.White);
                        hd.Cell().Element(C).AlignRight().Text("SUBTOTAL").FontSize(8).Bold().FontColor(Colors.White);
                    });
                    int i = 0;
                    foreach (var l in detalle)
                    {
                        var fondo = i++ % 2 == 0 ? "#ffffff" : "#f6f7f9";
                        IContainer C(IContainer c) => c.Background(fondo).BorderBottom(0.5f).BorderColor("#e5e7eb").PaddingVertical(3.5f).PaddingHorizontal(4);
                        table.Cell().Element(C).AlignCenter().Text(l.Cantidad.ToString()).Bold();
                        table.Cell().Element(C).Text(t => { t.Span(l.Descripcion); t.Span($"  · {l.Codigo}").FontSize(7.5f).FontColor("#9ca3af"); });
                        table.Cell().Element(C).AlignRight().Text(M(l.Precio));
                        table.Cell().Element(C).AlignRight().Text(M(l.Subtotal)).SemiBold();
                    }
                });
                col.Item().PaddingTop(4).AlignRight().Background(naranja).CornerRadius(6).PaddingVertical(5).PaddingHorizontal(10)
                    .Text($"TOTAL DEL PEDIDO   {M(detalle.Sum(l => l.Subtotal))}").FontSize(12).Bold().FontColor(Colors.White);

                if (hojas.Count > 0)
                {
                    col.Item().PaddingTop(7, Unit.Millimetre).PaddingBottom(2).Text("Reparto por alumno").FontSize(12).Bold();
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); });
                        foreach (var h in hojas)
                            table.Cell().Padding(2).Border(0.5f).BorderColor("#e5e7eb").Background(h.EsNene ? "#eff6ff" : "#fdf2f8")
                                .PaddingVertical(4).PaddingHorizontal(6).Row(r =>
                                {
                                    r.RelativeItem().Text($"{(h.EsNene ? "Nene" : "Nena")} {h.Numero}").SemiBold();
                                    r.AutoItem().Text(M(h.Total));
                                });
                    });
                }
            });

            page.Footer().AlignCenter().Text(t =>
            {
                t.Span("Del Norte · Librerías y Jugueterías · «Somos parte de tu equipo» · Página ").FontSize(7).FontColor("#9ca3af");
                t.CurrentPageNumber().FontSize(7).FontColor("#9ca3af");
            });
        }
    }
}
