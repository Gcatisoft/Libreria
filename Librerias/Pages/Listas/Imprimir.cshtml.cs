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
    /// <summary>Hojas imprimibles: resumen del pedido y una hoja por alumno.</summary>
    public class ImprimirModel : PageModel
    {
        private readonly LibreriasContext _context;

        public ImprimirModel(LibreriasContext context)
        {
            _context = context;
        }

        public record Linea(string Codigo, string Descripcion, int Cantidad, decimal Precio)
        {
            public decimal Subtotal => Cantidad * Precio;
        }
        public record Hoja(int Numero, List<Linea> Lineas)
        {
            public decimal Total => Lineas.Sum(l => l.Subtotal);
        }

        public Pedido Pedido { get; set; }
        public string Docente { get; set; }
        public List<Linea> Detalle { get; set; } = new();
        public List<Hoja> Hojas { get; set; } = new();
        public int? Alumno { get; set; }

        public async Task<IActionResult> OnGetAsync(int id, int? alumno)
        {
            Pedido = await _context.Pedido.Include(p => p.Usuarios).AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
            if (Pedido == null) return NotFound();
            if (!User.EsAdmin() && Pedido.IdUsuarioCreo != User.IdUsuario()) return Forbid();
            Alumno = alumno;
            Docente = Pedido.Usuarios == null ? "" : $"{Pedido.Usuarios.Nombre} {Pedido.Usuarios.Apellido}".Trim();

            var nombres = await (from d in _context.PedidoDetalles
                                 where d.IdPedido == id
                                 join a in _context.Articulos on d.CodigoArticulo equals a.Codigo
                                 select new { a.Codigo, a.Descripcion })
                                .Distinct()
                                .ToDictionaryAsync(x => x.Codigo, x => x.Descripcion);
            string Nombre(string c) => nombres.TryGetValue(c, out var n) ? n : c;

            Detalle = (await _context.PedidoDetalles.Where(d => d.IdPedido == id).ToListAsync())
                .Select(d => new Linea(d.CodigoArticulo, Nombre(d.CodigoArticulo), d.Cantidad, d.Precio))
                .OrderBy(l => l.Descripcion).ToList();

            var q = _context.PedidoAlumnos.Where(a => a.IdPedido == id);
            if (alumno.HasValue) q = q.Where(a => a.NumeroAlumno == alumno.Value);
            Hojas = (await q.ToListAsync())
                .GroupBy(a => a.NumeroAlumno)
                .OrderBy(g => g.Key)
                .Select(g => new Hoja(g.Key, g.Select(a => new Linea(a.CodigoArticulo, Nombre(a.CodigoArticulo), a.Cantidad, a.Precio))
                                              .OrderBy(l => l.Descripcion).ToList()))
                .ToList();
            return Page();
        }
    }
}
