using Librerias.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace Librerias.Pages.Configuraciones.Articulos
{
    /// <summary>Alta (sin id) y edicion de articulos con su precio y foto.</summary>
    public class EditModel : PageModel
    {
        private readonly LibreriasContext _context;

        public EditModel(LibreriasContext context)
        {
            _context = context;
        }

        public class ArticuloInput
        {
            public int Id { get; set; }

            [Required(ErrorMessage = "Ingresá el código.")]
            [StringLength(50)]
            public string Codigo { get; set; }

            [Required(ErrorMessage = "Ingresá la descripción.")]
            [StringLength(250)]
            public string Descripcion { get; set; }

            [Required(ErrorMessage = "Elegí o escribí una categoría.")]
            [StringLength(100)]
            public string Categoria { get; set; }

            [Required(ErrorMessage = "Ingresá el precio.")]
            [Range(0, 99999999, ErrorMessage = "El precio no es válido.")]
            public decimal? Precio { get; set; }

            [StringLength(1000)]
            public string Imagen { get; set; }
        }

        [BindProperty]
        public ArticuloInput Input { get; set; } = new();
        public bool EsNuevo => Input.Id == 0;
        public bool Usado { get; set; }
        public List<string> Categorias { get; set; } = new();

        private async Task CargarListas()
        {
            Categorias = await _context.Articulos.Where(a => a.Categoria != null && a.Categoria != "")
                .Select(a => a.Categoria).Distinct().OrderBy(c => c).ToListAsync();
            if (!EsNuevo)
                Usado = await _context.PedidoDetalles.AnyAsync(d => d.CodigoArticulo == Input.Codigo);
        }

        public async Task<IActionResult> OnGetAsync(int? id)
        {
            if (id.HasValue)
            {
                var art = await _context.Articulos.FirstOrDefaultAsync(m => m.ID == id);
                if (art == null) return NotFound();
                var precio = await _context.Precios.Where(p => p.Codigo == art.Codigo).Select(p => (decimal?)p.Precio).FirstOrDefaultAsync();
                Input = new ArticuloInput
                {
                    Id = art.ID,
                    Codigo = art.Codigo,
                    Descripcion = art.Descripcion,
                    Categoria = art.Categoria,
                    Imagen = art.Imagen,
                    Precio = precio
                };
            }
            await CargarListas();
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            Input.Codigo = Input.Codigo?.Trim();
            Input.Categoria = Input.Categoria?.Trim().ToUpperInvariant();

            Models.Articulos art = null;
            if (!EsNuevo)
            {
                art = await _context.Articulos.FirstOrDefaultAsync(a => a.ID == Input.Id);
                if (art == null) return NotFound();
                Input.Codigo = art.Codigo; // el codigo no se cambia: lo usan los pedidos y los precios
            }
            else if (!string.IsNullOrEmpty(Input.Codigo) && await _context.Articulos.AnyAsync(a => a.Codigo == Input.Codigo))
            {
                ModelState.AddModelError("Input.Codigo", "Ya existe un artículo con ese código.");
            }

            if (!string.IsNullOrWhiteSpace(Input.Imagen)
                && !Input.Imagen.Trim().StartsWith("https://", System.StringComparison.OrdinalIgnoreCase)
                && !Input.Imagen.Trim().StartsWith("http://", System.StringComparison.OrdinalIgnoreCase))
                ModelState.AddModelError(string.Empty, "El link de la foto tiene que empezar con http:// o https://");

            if (!ModelState.IsValid)
            {
                await CargarListas();
                return Page();
            }

            if (art == null)
            {
                art = new Models.Articulos { Codigo = Input.Codigo };
                _context.Articulos.Add(art);
            }
            art.Descripcion = Input.Descripcion.Trim();
            art.Categoria = Input.Categoria;
            art.Imagen = string.IsNullOrWhiteSpace(Input.Imagen) ? null : Input.Imagen.Trim();

            var precio = await _context.Precios.FirstOrDefaultAsync(p => p.Codigo == art.Codigo);
            if (precio == null)
                _context.Precios.Add(new Precios { Codigo = art.Codigo, Precio = Input.Precio ?? 0 });
            else
                precio.Precio = Input.Precio ?? 0;

            await _context.SaveChangesAsync();
            TempData["Ok"] = EsNuevo ? "Artículo creado" : "Cambios guardados";
            return RedirectToPage("./Index");
        }
    }
}
