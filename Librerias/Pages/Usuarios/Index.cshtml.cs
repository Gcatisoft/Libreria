using Librerias.Models;
using Librerias.Utilidades;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace Librerias.Pages.Configuraciones.Usuarios
{
    public class IndexModel : PageModel
    {
        private readonly LibreriasContext _context;

        public IndexModel(LibreriasContext context)
        {
            _context = context;
        }

        public class Fila
        {
            public Models.Usuarios Usuario { get; set; }
            public int Pedidos { get; set; }
        }

        public List<Fila> Usuarios { get; set; } = new();

        public async Task OnGetAsync()
        {
            var conteo = await _context.Pedido
                .GroupBy(p => p.IdUsuarioCreo)
                .Select(g => new { g.Key, Cantidad = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Cantidad);

            var lista = await _context.Usuarios.OrderBy(u => u.Apellido).ThenBy(u => u.Nombre).ToListAsync();
            Usuarios = lista.Select(u => new Fila { Usuario = u, Pedidos = conteo.GetValueOrDefault(u.Id) }).ToList();
        }

        public async Task<IActionResult> OnPostEstadoAsync(int id)
        {
            if (id == User.IdUsuario())
            {
                TempData["Error"] = "No podés deshabilitar tu propio usuario.";
                return RedirectToPage();
            }
            var u = await _context.Usuarios.FindAsync(id);
            if (u == null) return NotFound();

            u.Borrado = !u.Borrado;
            u.FechaBorrado = u.Borrado ? DateTime.Now : null;
            await _context.SaveChangesAsync();
            TempData["Ok"] = u.Borrado ? "Usuario deshabilitado" : "Usuario habilitado";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostBlanquearAsync(int id)
        {
            var u = await _context.Usuarios.FindAsync(id);
            if (u == null) return NotFound();

            const string letras = "abcdefghjkmnpqrstuvwxyz23456789";
            var clave = new string(Enumerable.Range(0, 8).Select(_ => letras[RandomNumberGenerator.GetInt32(letras.Length)]).ToArray());
            u.Clave = LoginModel.EncodePasswordToBase64(clave);
            await _context.SaveChangesAsync();

            TempData["ClaveTemporal"] = clave;
            TempData["ClaveTemporalDe"] = $"{u.Nombre} {u.Apellido} ({u.Email})";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostEliminarAsync(int id)
        {
            if (id == User.IdUsuario())
            {
                TempData["Error"] = "No podés eliminar tu propio usuario.";
                return RedirectToPage();
            }
            var u = await _context.Usuarios.FindAsync(id);
            if (u == null) return NotFound();

            if (await _context.Pedido.AnyAsync(p => p.IdUsuarioCreo == id))
            {
                TempData["Error"] = "Tiene pedidos cargados: deshabilitalo en lugar de eliminarlo.";
                return RedirectToPage();
            }
            _context.Usuarios.Remove(u);
            await _context.SaveChangesAsync();
            TempData["Ok"] = "Usuario eliminado";
            return RedirectToPage();
        }
    }
}
