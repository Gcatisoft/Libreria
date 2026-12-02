using Librerias.Models;
using Librerias.Utilidades;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

namespace Librerias.Pages.Configuraciones.Usuarios
{
    public class EditModel : PageModel
    {
        private readonly LibreriasContext _context;

        public EditModel(LibreriasContext context)
        {
            _context = context;
        }

        [BindProperty]
        public UsuarioInput Input { get; set; }
        public bool EsUnoMismo => Input?.Id == User.IdUsuario();
        public Models.Usuarios Original { get; set; }

        public async Task<IActionResult> OnGetAsync(int? id)
        {
            if (id == null) return NotFound();
            Original = await _context.Usuarios.FirstOrDefaultAsync(m => m.Id == id);
            if (Original == null) return NotFound();
            Input = UsuarioInput.Desde(Original);
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            Original = await _context.Usuarios.FirstOrDefaultAsync(m => m.Id == Input.Id);
            if (Original == null) return NotFound();

            var email = Input.Email?.Trim().ToLower();
            if (!string.IsNullOrEmpty(email) && await _context.Usuarios.AnyAsync(u => u.Id != Input.Id && u.Email.ToLower() == email))
                ModelState.AddModelError("Input.Email", "Ya existe otro usuario con ese email.");

            if (!ModelState.IsValid) return Page();

            Input.CopiarA(Original);
            // Un administrador no puede quitarse a si mismo el permiso.
            if (!EsUnoMismo) Original.Admin = Input.Admin;
            if (!string.IsNullOrEmpty(Input.Clave))
                Original.Clave = LoginModel.EncodePasswordToBase64(Input.Clave);

            await _context.SaveChangesAsync();
            TempData["Ok"] = "Cambios guardados";
            return RedirectToPage("./Index");
        }
    }
}
