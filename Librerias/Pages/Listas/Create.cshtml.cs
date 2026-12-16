using Librerias.Models;
using Librerias.Utilidades;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Librerias.Pages.Listas
{
    /// <summary>Armado de pedidos: nuevo, edicion (?id=) o copia de otro (?copiar=).</summary>
    public class CreateModel : PageModel
    {
        private readonly LibreriasContext _context;

        public CreateModel(LibreriasContext context)
        {
            _context = context;
        }

        /// <summary>Articulo del catalogo con nombres cortos para que el JSON de la pagina pese poco.</summary>
        public record ArticuloVM(int i, string c, string n, string cat, string img, decimal p);
        public record DocenteVM(int id, string nombre);
        public record PedidoVM(int id, string nombreLista, int cantidadAlumnos, int? cantidadNenes, int idUsuario, string nombreEscuela,
                               string nombreSalita, string observaciones, string logoEscuela, Dictionary<string, int> items,
                               List<AlumnoDTO> alumnos);
        public record LogoVM(string url, string escuela);

        public List<ArticuloVM> Articulos { get; set; } = new();
        public List<DocenteVM> Docentes { get; set; } = new();
        public PedidoVM Pedido { get; set; }
        public bool EsEdicion { get; set; }
        public bool EsAdmin { get; set; }

        /// <summary>Logos de escuela que el docente ya uso, para no tener que subirlos de nuevo.</summary>
        public List<LogoVM> LogosAnteriores { get; set; } = new();

        public async Task<IActionResult> OnGetAsync(int? id, int? copiar)
        {
            EsAdmin = User.EsAdmin();

            var origen = id ?? copiar;
            if (origen.HasValue)
            {
                var p = await _context.Pedido.AsNoTracking().FirstOrDefaultAsync(x => x.Id == origen.Value);
                if (p == null) return NotFound();
                if (!EsAdmin && p.IdUsuarioCreo != User.IdUsuario()) return Forbid();

                var items = await _context.PedidoDetalles.Where(d => d.IdPedido == p.Id)
                    .GroupBy(d => d.CodigoArticulo)
                    .Select(g => new { g.Key, Cantidad = g.Sum(x => x.Cantidad) })
                    .ToDictionaryAsync(x => x.Key, x => x.Cantidad);

                var alumnos = await _context.AlumnosContacto.Where(a => a.IdPedido == p.Id)
                    .OrderBy(a => a.NumeroAlumno)
                    .Select(a => new AlumnoDTO { Nombre = a.Nombre, Email = a.Email, Whatsapp = a.Whatsapp })
                    .ToListAsync();

                EsEdicion = id.HasValue;
                Pedido = new PedidoVM(
                    EsEdicion ? p.Id : 0,
                    EsEdicion ? p.NombreLista : $"{p.NombreLista} (copia)",
                    p.CantidadAlumnos,
                    p.CantidadNenes,
                    EsEdicion ? p.IdUsuarioCreo : User.IdUsuario(),
                    p.NombreEscuela, p.NombreSalita, p.Observaciones, p.LogoEscuela, items, alumnos);
            }

            // Los dados de baja en Tango no se ofrecen, salvo los que ya estan en el pedido que se edita.
            var enPedido = EsEdicion ? Pedido.items.Keys.ToList() : new List<string>();
            Articulos = await (from a in _context.Articulos
                               where a.Activo || enPedido.Contains(a.Codigo)
                               join pr in _context.Precios on a.Codigo equals pr.Codigo into ps
                               from pr in ps.DefaultIfEmpty()
                               orderby a.Descripcion
                               select new ArticuloVM(a.ID, a.Codigo, a.Descripcion, a.Categoria, a.Imagen, pr == null ? 0 : pr.Precio))
                              .ToListAsync();

            // Ultimos logos distintos del docente (el admin ve los de todos).
            var idUsuario = User.IdUsuario();
            var conLogo = await _context.Pedido.AsNoTracking()
                .Where(x => x.LogoEscuela != null && (EsAdmin || x.IdUsuarioCreo == idUsuario))
                .OrderByDescending(x => x.Id)
                .Select(x => new { x.LogoEscuela, x.NombreEscuela })
                .Take(60).ToListAsync();
            LogosAnteriores = conLogo.GroupBy(x => x.LogoEscuela).Select(g => new LogoVM(g.Key, g.First().NombreEscuela)).Take(6).ToList();

            if (EsAdmin)
            {
                Docentes = await _context.Usuarios.Where(u => !u.Borrado)
                    .OrderBy(u => u.Nombre).ThenBy(u => u.Apellido)
                    .Select(u => new DocenteVM(u.Id, (u.Nombre + " " + u.Apellido).Trim() + " (" + u.Email + ")"))
                    .ToListAsync();
            }
            return Page();
        }
    }
}
