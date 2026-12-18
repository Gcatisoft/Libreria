using Librerias.Models;
using Librerias.Utilidades;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Librerias.Pages
{
    /// <summary>
    /// Buzón de sugerencias. Cualquier usuario escribe; el administrador ve todas y las marca como leídas.
    /// </summary>
    public class SugerenciasModel : PageModel
    {
        public const int MaxLargo = 2000;
        private const int MaxPorDia = 20;

        private readonly LibreriasContext _context;

        public SugerenciasModel(LibreriasContext context)
        {
            _context = context;
        }

        public record Fila(int Id, string Texto, DateTime Fecha, bool Leida, string Autor, string Email);

        public bool EsAdmin { get; set; }
        public List<Fila> Lista { get; set; } = new();
        public int SinLeer { get; set; }

        [BindProperty]
        public string Texto { get; set; }

        /// <summary>Argentina no tiene horario de verano: UTC-3 todo el año.</summary>
        public static DateTime HoraArgentina(DateTime utc) => utc.AddHours(-3);

        public async Task OnGetAsync()
        {
            await Cargar();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var texto = (Texto ?? "").Trim();
            if (texto.Length < 3)
            {
                ModelState.AddModelError(nameof(Texto), "Escribí tu sugerencia antes de enviarla.");
            }
            else if (texto.Length > MaxLargo)
            {
                ModelState.AddModelError(nameof(Texto), $"La sugerencia puede tener hasta {MaxLargo} letras.");
            }
            else
            {
                var idUsuario = User.IdUsuario();
                var desde = DateTime.UtcNow.AddDays(-1);
                var hoy = await _context.Sugerencias.CountAsync(s => s.IdUsuario == idUsuario && s.Fecha >= desde);
                if (hoy >= MaxPorDia)
                    ModelState.AddModelError(nameof(Texto), "Ya enviaste muchas sugerencias hoy. Probá de nuevo mañana.");
                else
                {
                    _context.Sugerencias.Add(new Sugerencia { IdUsuario = idUsuario, Texto = texto, Fecha = DateTime.UtcNow });
                    await _context.SaveChangesAsync();
                    TempData["Ok"] = "¡Gracias! Recibimos tu sugerencia.";
                    return RedirectToPage();
                }
            }

            await Cargar();
            return Page();
        }

        public async Task<IActionResult> OnPostLeidaAsync(int id, bool leida = true)
        {
            if (!User.EsAdmin()) return Forbid();
            var s = await _context.Sugerencias.FindAsync(id);
            if (s != null)
            {
                s.Leida = leida;
                await _context.SaveChangesAsync();
            }
            return RedirectToPage();
        }

        private async Task Cargar()
        {
            EsAdmin = User.EsAdmin();
            var idUsuario = User.IdUsuario();

            var q = _context.Sugerencias.AsNoTracking();
            if (!EsAdmin) q = q.Where(s => s.IdUsuario == idUsuario);

            Lista = await (from s in q
                           join u in _context.Usuarios on s.IdUsuario equals u.Id into us
                           from u in us.DefaultIfEmpty()
                           orderby s.Leida, s.Fecha descending
                           select new Fila(s.Id, s.Texto, s.Fecha, s.Leida,
                               u == null ? "Usuario borrado" : ((u.Nombre ?? "") + " " + (u.Apellido ?? "")).Trim(),
                               u == null ? null : u.Email))
                          .Take(200)
                          .ToListAsync();

            if (!EsAdmin) Lista = Lista.OrderByDescending(s => s.Fecha).ToList();
            SinLeer = Lista.Count(s => !s.Leida);
        }
    }
}
