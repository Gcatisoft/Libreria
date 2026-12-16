using Librerias.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Librerias.Pages.Reportes
{
    /// <summary>Estadisticas y reportes para el administrador (con filtros y exportacion a Excel/CSV).</summary>
    public class IndexModel : PageModel
    {
        private readonly LibreriasContext _context;
        private static readonly CultureInfo Ar = new("es-AR");

        public IndexModel(LibreriasContext context)
        {
            _context = context;
        }

        [BindProperty(SupportsGet = true)] public DateTime? Desde { get; set; }
        [BindProperty(SupportsGet = true)] public DateTime? Hasta { get; set; }
        [BindProperty(SupportsGet = true)] public int? Docente { get; set; }

        public record Mes(DateTime Inicio, int Pedidos, decimal Importe, int Alumnos);
        public record FilaArticulo(string Codigo, string Descripcion, string Categoria, string Imagen, int Unidades, decimal Importe, int Pedidos);
        public record FilaGrupo(string Nombre, int Pedidos, int Alumnos, int Unidades, decimal Importe, DateTime? Ultimo);

        public int CantPedidos { get; set; }
        public decimal Importe { get; set; }
        public int Alumnos { get; set; }
        public int Unidades { get; set; }
        public int CantDocentes { get; set; }
        public int CantEscuelas { get; set; }
        public decimal PorAlumno => Alumnos > 0 ? Importe / Alumnos : 0;
        public decimal PorPedido => CantPedidos > 0 ? Importe / CantPedidos : 0;

        public List<Mes> Meses { get; set; } = new();
        public List<FilaArticulo> TopArticulos { get; set; } = new();
        public List<FilaGrupo> Categorias { get; set; } = new();
        public List<FilaGrupo> Escuelas { get; set; } = new();
        public List<FilaGrupo> Docentes { get; set; } = new();
        public List<(int Id, string Nombre)> ListaDocentes { get; set; } = new();

        public int ArtTotal { get; set; }
        public int ArtSinPrecio { get; set; }
        public int ArtSinFoto { get; set; }
        public int ArtSinCategoria { get; set; }
        public int ArtNuncaPedidos { get; set; }
        public int UsuariosActivos { get; set; }

        private record Datos(List<Pedido> Pedidos, List<FilaArticulo> Articulos);

        private async Task<Datos> CargarAsync()
        {
            var q = _context.Pedido.AsNoTracking().Include(p => p.Usuarios).AsQueryable();
            if (Desde.HasValue) q = q.Where(p => p.Fecha >= Desde.Value.Date);
            if (Hasta.HasValue) q = q.Where(p => p.Fecha < Hasta.Value.Date.AddDays(1));
            if (Docente.HasValue) q = q.Where(p => p.IdUsuarioCreo == Docente.Value);
            var pedidos = await q.OrderByDescending(p => p.Fecha).ToListAsync();

            var ids = pedidos.Select(p => p.Id).ToList();
            var detalles = await _context.PedidoDetalles.AsNoTracking().Where(d => ids.Contains(d.IdPedido)).ToListAsync();
            var codigos = detalles.Select(d => d.CodigoArticulo).Distinct().ToList();
            var arts = await _context.Articulos.AsNoTracking().Where(a => codigos.Contains(a.Codigo))
                .Select(a => new { a.Codigo, a.Descripcion, a.Categoria, a.Imagen }).ToListAsync();
            var porCodigo = arts.GroupBy(a => a.Codigo).ToDictionary(g => g.Key, g => g.First());

            var filas = detalles.GroupBy(d => d.CodigoArticulo).Select(g =>
            {
                porCodigo.TryGetValue(g.Key, out var a);
                return new FilaArticulo(g.Key, a?.Descripcion ?? g.Key, string.IsNullOrWhiteSpace(a?.Categoria) ? "SIN CATEGORÍA" : a.Categoria,
                    a?.Imagen, g.Sum(x => x.Cantidad), g.Sum(x => x.Cantidad * x.Precio), g.Select(x => x.IdPedido).Distinct().Count());
            }).OrderByDescending(f => f.Unidades).ThenBy(f => f.Descripcion).ToList();
            return new Datos(pedidos, filas);
        }

        private static string NombreDocente(Pedido p) =>
            p.Usuarios == null ? "(sin docente)" : $"{p.Usuarios.Nombre} {p.Usuarios.Apellido}".Trim();

        private static string NombreEscuela(Pedido p) =>
            string.IsNullOrWhiteSpace(p.NombreEscuela) ? "(sin escuela)" : p.NombreEscuela.Trim();

        public async Task OnGetAsync()
        {
            var (pedidos, articulos) = await CargarAsync();
            var unidadesPorPedido = await UnidadesPorPedidoAsync(pedidos);

            CantPedidos = pedidos.Count;
            Importe = pedidos.Sum(p => p.ImporteTotal);
            Alumnos = pedidos.Sum(p => p.CantidadAlumnos);
            Unidades = articulos.Sum(a => a.Unidades);
            CantDocentes = pedidos.Select(p => p.IdUsuarioCreo).Distinct().Count();
            CantEscuelas = pedidos.Select(p => NombreEscuela(p).ToLowerInvariant()).Distinct().Count();

            // Meses: el rango filtrado, o los ultimos 12 meses si no hay filtro.
            var fin = new DateTime((Hasta ?? DateTime.Today).Year, (Hasta ?? DateTime.Today).Month, 1);
            var inicio = Desde.HasValue ? new DateTime(Desde.Value.Year, Desde.Value.Month, 1) : fin.AddMonths(-11);
            if (inicio > fin) inicio = fin;
            if ((fin.Year - inicio.Year) * 12 + fin.Month - inicio.Month > 35) inicio = fin.AddMonths(-35);
            for (var m = inicio; m <= fin; m = m.AddMonths(1))
            {
                var delMes = pedidos.Where(p => p.Fecha.Year == m.Year && p.Fecha.Month == m.Month).ToList();
                Meses.Add(new Mes(m, delMes.Count, delMes.Sum(p => p.ImporteTotal), delMes.Sum(p => p.CantidadAlumnos)));
            }

            TopArticulos = articulos.Take(15).ToList();

            Categorias = articulos.GroupBy(a => a.Categoria)
                .Select(g => new FilaGrupo(g.Key, g.Sum(x => x.Pedidos), 0, g.Sum(x => x.Unidades), g.Sum(x => x.Importe), null))
                .OrderByDescending(c => c.Importe).ToList();

            FilaGrupo Agrupar(IGrouping<string, Pedido> g) => new(g.Key, g.Count(), g.Sum(p => p.CantidadAlumnos),
                g.Sum(p => unidadesPorPedido.GetValueOrDefault(p.Id)), g.Sum(p => p.ImporteTotal), g.Max(p => p.Fecha));
            Escuelas = pedidos.GroupBy(NombreEscuela, StringComparer.OrdinalIgnoreCase).Select(Agrupar).OrderByDescending(e => e.Importe).ToList();
            Docentes = pedidos.GroupBy(NombreDocente).Select(Agrupar).OrderByDescending(e => e.Importe).ToList();

            ListaDocentes = (await _context.Usuarios.AsNoTracking().OrderBy(u => u.Nombre).ThenBy(u => u.Apellido)
                    .Select(u => new { u.Id, u.Nombre, u.Apellido, u.Email }).ToListAsync())
                .Select(u => (u.Id, $"{u.Nombre} {u.Apellido}".Trim() is var n && n.Length > 0 ? n : u.Email)).ToList();

            // Salud del catalogo (no depende de los filtros).
            ArtTotal = await _context.Articulos.CountAsync(a => a.Activo);
            var conPrecio = _context.Precios.Where(p => p.Precio > 0).Select(p => p.Codigo);
            ArtSinPrecio = await _context.Articulos.CountAsync(a => a.Activo && !conPrecio.Contains(a.Codigo));
            ArtSinFoto = await _context.Articulos.CountAsync(a => a.Activo && (a.Imagen == null || a.Imagen == ""));
            ArtSinCategoria = await _context.Articulos.CountAsync(a => a.Activo && (a.Categoria == null || a.Categoria == ""));
            var pedidosAlgunaVez = _context.PedidoDetalles.Select(d => d.CodigoArticulo);
            ArtNuncaPedidos = await _context.Articulos.CountAsync(a => a.Activo && !pedidosAlgunaVez.Contains(a.Codigo));
            UsuariosActivos = await _context.Usuarios.CountAsync(u => !u.Borrado);
        }

        private async Task<Dictionary<int, int>> UnidadesPorPedidoAsync(List<Pedido> pedidos)
        {
            var ids = pedidos.Select(p => p.Id).ToList();
            return await _context.PedidoDetalles.Where(d => ids.Contains(d.IdPedido))
                .GroupBy(d => d.IdPedido).Select(g => new { g.Key, U = g.Sum(x => x.Cantidad) })
                .ToDictionaryAsync(x => x.Key, x => x.U);
        }

        // ---------------- Exportaciones (CSV que abre Excel) ----------------
        private static string Csv(object v)
        {
            var s = v switch
            {
                null => "",
                decimal d => d.ToString("0.00", Ar),
                DateTime f => f.ToString("dd/MM/yyyy HH:mm"),
                _ => v.ToString()
            };
            // Evita que Excel interprete el texto como formula.
            if (s.Length > 0 && "=+-@".Contains(s[0]) && v is string) s = "'" + s;
            return s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }

        private FileContentResult ArchivoCsv(string nombre, IEnumerable<object[]> filas)
        {
            var sb = new StringBuilder();
            foreach (var f in filas) sb.AppendLine(string.Join(";", f.Select(Csv)));
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            return File(bytes, "text/csv; charset=utf-8", $"{nombre}-{DateTime.Now:yyyyMMdd-HHmm}.csv");
        }

        public async Task<IActionResult> OnGetExportarAsync(string tipo)
        {
            var (pedidos, articulos) = await CargarAsync();
            switch (tipo)
            {
                case "pedidos":
                {
                    var unidades = await UnidadesPorPedidoAsync(pedidos);
                    var filas = new List<object[]> { new object[] { "N° pedido", "Fecha", "Lista", "Escuela", "Aula / grado", "Docente", "Email docente", "Alumnos", "Nenes", "Útiles", "Importe", "Observaciones" } };
                    filas.AddRange(pedidos.Select(p => new object[] { p.Id, p.Fecha, p.NombreLista, p.NombreEscuela, p.NombreSalita, NombreDocente(p), p.Usuarios?.Email,
                        p.CantidadAlumnos, p.CantidadNenes, unidades.GetValueOrDefault(p.Id), p.ImporteTotal, p.Observaciones }));
                    return ArchivoCsv("pedidos", filas);
                }
                case "articulos":
                {
                    var filas = new List<object[]> { new object[] { "Código", "Artículo", "Categoría", "Unidades a preparar", "En cuántos pedidos", "Importe" } };
                    filas.AddRange(articulos.Select(a => new object[] { a.Codigo, a.Descripcion, a.Categoria, a.Unidades, a.Pedidos, a.Importe }));
                    return ArchivoCsv("articulos-consolidado", filas);
                }
                case "escuelas":
                {
                    var unidades = await UnidadesPorPedidoAsync(pedidos);
                    var filas = new List<object[]> { new object[] { "Escuela", "Pedidos", "Alumnos", "Útiles", "Importe", "Último pedido" } };
                    filas.AddRange(pedidos.GroupBy(NombreEscuela, StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key)
                        .Select(g => new object[] { g.Key, g.Count(), g.Sum(p => p.CantidadAlumnos), g.Sum(p => unidades.GetValueOrDefault(p.Id)), g.Sum(p => p.ImporteTotal), g.Max(p => p.Fecha) }));
                    return ArchivoCsv("escuelas", filas);
                }
                case "detalle":
                {
                    var ids = pedidos.Select(p => p.Id).ToList();
                    var nombres = articulos.ToDictionary(a => a.Codigo, a => a.Descripcion);
                    var det = await _context.PedidoDetalles.AsNoTracking().Where(d => ids.Contains(d.IdPedido)).ToListAsync();
                    var porId = pedidos.ToDictionary(p => p.Id);
                    var filas = new List<object[]> { new object[] { "N° pedido", "Fecha", "Escuela", "Aula / grado", "Docente", "Código", "Artículo", "Cantidad", "Precio", "Subtotal" } };
                    filas.AddRange(det.OrderBy(d => d.IdPedido).ThenBy(d => nombres.GetValueOrDefault(d.CodigoArticulo)).Select(d =>
                    {
                        var p = porId[d.IdPedido];
                        return new object[] { p.Id, p.Fecha, p.NombreEscuela, p.NombreSalita, NombreDocente(p), d.CodigoArticulo,
                            nombres.GetValueOrDefault(d.CodigoArticulo, d.CodigoArticulo), d.Cantidad, d.Precio, d.Cantidad * d.Precio };
                    }));
                    return ArchivoCsv("pedidos-detalle", filas);
                }
                default:
                    return NotFound();
            }
        }
    }
}
