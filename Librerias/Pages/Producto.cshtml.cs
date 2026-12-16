using Librerias.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Librerias.Pages
{
    /// <summary>Ficha de un articulo (/producto/{id}): foto ampliable, precio y cantidad para el pedido.</summary>
    public class ProductoModel : PageModel
    {
        private readonly LibreriasContext _context;

        public ProductoModel(LibreriasContext context)
        {
            _context = context;
        }

        public Listas.CreateModel.ArticuloVM Articulo { get; set; }
        public List<Listas.CreateModel.ArticuloVM> Relacionados { get; set; } = new();

        /// <summary>Pedido que se esta armando: 0 = nuevo; otro numero = edicion de ese pedido.</summary>
        public int PedidoId { get; set; }

        public async Task<IActionResult> OnGetAsync(int id, int pedido = 0)
        {
            PedidoId = pedido < 0 ? 0 : pedido;

            Articulo = await (from a in _context.Articulos
                              where a.ID == id
                              join pr in _context.Precios on a.Codigo equals pr.Codigo into ps
                              from pr in ps.DefaultIfEmpty()
                              select new Listas.CreateModel.ArticuloVM(a.ID, a.Codigo, a.Descripcion, a.Categoria, a.Imagen, pr == null ? 0 : pr.Precio))
                             .FirstOrDefaultAsync();
            if (Articulo == null) return NotFound();

            // Otros articulos de la misma categoria, primero los que tienen foto y precio.
            Relacionados = await (from a in _context.Articulos
                                  where a.Categoria == Articulo.cat && a.ID != id && a.Activo
                                  join pr in _context.Precios on a.Codigo equals pr.Codigo
                                  where pr.Precio > 0
                                  orderby (a.Imagen == null || a.Imagen == "") ? 1 : 0, a.Descripcion
                                  select new Listas.CreateModel.ArticuloVM(a.ID, a.Codigo, a.Descripcion, a.Categoria, a.Imagen, pr.Precio))
                                 .Take(8)
                                 .ToListAsync();
            return Page();
        }
    }
}
