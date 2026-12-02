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
                               string nombreSalita, string observaciones, Dictionary<string, int> items);

        public List<ArticuloVM> Articulos { get; set; } = new();
        public List<DocenteVM> Docentes { get; set; } = new();
        public PedidoVM Pedido { get; set; }
        public bool EsEdicion { get; set; }
        public bool EsAdmin { get; set; }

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

                EsEdicion = id.HasValue;
                Pedido = new PedidoVM(
                    EsEdicion ? p.Id : 0,
                    EsEdicion ? p.NombreLista : $"{p.NombreLista} (copia)",
                    p.CantidadAlumnos,
                    p.CantidadNenes,
                    EsEdicion ? p.IdUsuarioCreo : User.IdUsuario(),
                    p.NombreEscuela, p.NombreSalita, p.Observaciones, items);
            }

            Articulos = await (from a in _context.Articulos
                               join pr in _context.Precios on a.Codigo equals pr.Codigo into ps
                               from pr in ps.DefaultIfEmpty()
                               orderby a.Descripcion
                               select new ArticuloVM(a.ID, a.Codigo, a.Descripcion, a.Categoria, a.Imagen, pr == null ? 0 : pr.Precio))
                              .ToListAsync();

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
