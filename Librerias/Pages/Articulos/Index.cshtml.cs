using Librerias.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Librerias.Pages.Configuraciones.Articulos
{
    public class IndexModel : PageModel
    {
        private readonly LibreriasContext _context;

        public IndexModel(LibreriasContext context)
        {
            _context = context;
        }

        public record Item(int id, string codigo, string descripcion, string categoria, string imagen, decimal? precio, bool usado);

        public List<Item> Articulos { get; set; } = new();

        public async Task OnGetAsync()
        {
            var usados = (await _context.PedidoDetalles.Select(d => d.CodigoArticulo).Distinct().ToListAsync()).ToHashSet();
            Articulos = (await (from a in _context.Articulos
                                where a.Activo   // los dados de baja en Tango vuelven solos si reaparecen
                                join p in _context.Precios on a.Codigo equals p.Codigo into ps
                                from p in ps.DefaultIfEmpty()
                                orderby a.Descripcion
                                select new { a.ID, a.Codigo, a.Descripcion, a.Categoria, a.Imagen, Precio = p == null ? (decimal?)null : p.Precio })
                                .ToListAsync())
                .Select(a => new Item(a.ID, a.Codigo, a.Descripcion, a.Categoria, a.Imagen, a.Precio, usados.Contains(a.Codigo)))
                .ToList();
        }

        public async Task<IActionResult> OnPostEliminarAsync(int id)
        {
            var art = await _context.Articulos.FindAsync(id);
            if (art == null) return NotFound();

            if (await _context.PedidoDetalles.AnyAsync(d => d.CodigoArticulo == art.Codigo))
            {
                TempData["Error"] = "Ese artículo está en pedidos cargados y no se puede eliminar.";
                return RedirectToPage();
            }
            _context.Precios.RemoveRange(_context.Precios.Where(p => p.Codigo == art.Codigo));
            _context.Articulos.Remove(art);
            await _context.SaveChangesAsync();
            TempData["Ok"] = "Artículo eliminado";
            return RedirectToPage();
        }

        public class PrecioInput
        {
            public string Codigo { get; set; }
            public decimal Precio { get; set; }
        }

        /// <summary>Edicion rapida del precio desde el listado.</summary>
        public async Task<IActionResult> OnPostPrecioAsync([FromBody] PrecioInput input)
        {
            if (input == null || string.IsNullOrWhiteSpace(input.Codigo) || input.Precio < 0 || input.Precio > 99999999)
                return BadRequest(new { message = "Precio no válido." });
            if (!await _context.Articulos.AnyAsync(a => a.Codigo == input.Codigo))
                return NotFound(new { message = "El artículo no existe." });

            var precio = await _context.Precios.FirstOrDefaultAsync(p => p.Codigo == input.Codigo);
            if (precio == null)
                _context.Precios.Add(new Precios { Codigo = input.Codigo, Precio = input.Precio });
            else
                precio.Precio = input.Precio;
            await _context.SaveChangesAsync();
            return new JsonResult(new { ok = true, precio = input.Precio });
        }
    }
}
