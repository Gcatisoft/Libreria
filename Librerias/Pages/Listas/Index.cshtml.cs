using Librerias.Models;
using Librerias.Utilidades;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Librerias.Pages.Listas
{
    public class IndexModel : PageModel
    {
        private readonly LibreriasContext _context;

        public IndexModel(LibreriasContext context)
        {
            _context = context;
        }

        public List<Pedido> Pedidos { get; set; } = new();
        public bool EsAdmin { get; set; }

        public async Task OnGetAsync()
        {
            EsAdmin = User.EsAdmin();
            var q = _context.Pedido.Include(g => g.Usuarios).AsNoTracking();
            if (!EsAdmin)
            {
                var id = User.IdUsuario();
                q = q.Where(g => g.IdUsuarioCreo == id);
            }
            Pedidos = await q.OrderByDescending(p => p.Fecha).ToListAsync();
        }
    }
}
