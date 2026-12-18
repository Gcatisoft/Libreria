using Librerias.Models;
using Librerias.Utilidades;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Librerias.Pages
{
    public class IndexModel : PageModel
    {
        private readonly LibreriasContext _context;

        public IndexModel(LibreriasContext context)
        {
            _context = context;
        }

        public record Top(string Codigo, string Descripcion, string Imagen, int Cantidad);

        public bool EsAdmin { get; set; }
        public int CantPedidos { get; set; }
        public decimal Importe { get; set; }
        public int Alumnos { get; set; }
        public int CantArticulos { get; set; }
        public int CantUsuarios { get; set; }
        public List<Pedido> Recientes { get; set; } = new();
        public List<Top> MasPedidos { get; set; } = new();

        /// <summary>Novedades: los ultimos 5 articulos dados de alta (ID mas alto) que ya se pueden pedir.</summary>
        public List<Listas.CreateModel.ArticuloVM> Novedades { get; set; } = new();

        public async Task OnGetAsync()
        {
            EsAdmin = User.EsAdmin();
            var idUsuario = User.IdUsuario();
            var pedidos = _context.Pedido.AsNoTracking();
            if (!EsAdmin) pedidos = pedidos.Where(p => p.IdUsuarioCreo == idUsuario);

            CantPedidos = await pedidos.CountAsync();
            Importe = await pedidos.SumAsync(p => (decimal?)p.ImporteTotal) ?? 0;
            Alumnos = await pedidos.SumAsync(p => (int?)p.CantidadAlumnos) ?? 0;
            Novedades = await (from a in _context.Articulos.AsNoTracking()
                               where a.Activo
                               join pr in _context.Precios on a.Codigo equals pr.Codigo
                               where pr.Precio > 0
                               orderby a.ID descending
                               select new Listas.CreateModel.ArticuloVM(a.ID, a.Codigo, a.Descripcion, a.Categoria, a.Imagen, pr.Precio))
                              .Take(5)
                              .ToListAsync();

            Recientes = await pedidos.Include(p => p.Usuarios).OrderByDescending(p => p.Fecha).Take(6).ToListAsync();

            if (EsAdmin)
            {
                CantArticulos = await _context.Articulos.CountAsync(a => a.Activo);
                CantUsuarios = await _context.Usuarios.CountAsync(u => !u.Borrado);
            }

            var ids = pedidos.Select(p => p.Id);
            var top = await _context.PedidoDetalles
                .Where(d => ids.Contains(d.IdPedido))
                .GroupBy(d => d.CodigoArticulo)
                .Select(g => new { Codigo = g.Key, Cantidad = g.Sum(x => x.Cantidad) })
                .OrderByDescending(x => x.Cantidad)
                .Take(5)
                .ToListAsync();
            var codigos = top.Select(t => t.Codigo).ToList();
            var arts = await _context.Articulos.Where(a => codigos.Contains(a.Codigo))
                .ToDictionaryAsync(a => a.Codigo);
            MasPedidos = top.Select(t => new Top(t.Codigo,
                    arts.TryGetValue(t.Codigo, out var a) ? a.Descripcion : t.Codigo,
                    arts.TryGetValue(t.Codigo, out var b) ? b.Imagen : null,
                    t.Cantidad))
                .ToList();
        }
    }
}
