using Librerias.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading.Tasks;

namespace Librerias.Pages
{
    [AllowAnonymous]
    public class CrearUsuario : PageModel
    {
        private readonly LibreriasContext _context;

        [BindProperty]
        public UsuarioInput Input { get; set; } = new();

        public CrearUsuario(LibreriasContext context)
        {
            _context = context;
        }

        public void OnGet() { }

        public async Task<IActionResult> OnPostAsync()
        {
            if (string.IsNullOrEmpty(Input.Clave))
                ModelState.AddModelError("Input.Clave", "Ingresá una clave.");

            var email = Input.Email?.Trim().ToLower();
            if (!string.IsNullOrEmpty(email) && await _context.Usuarios.AnyAsync(u => u.Email.ToLower() == email))
                ModelState.AddModelError("Input.Email", "Ya existe una cuenta con ese email.");

            if (!ModelState.IsValid) return Page();

            var usuario = new Models.Usuarios
            {
                Clave = LoginModel.EncodePasswordToBase64(Input.Clave),
                FechaGrabado = DateTime.Now,
                Borrado = false,
                Admin = false
            };
            Input.CopiarA(usuario);
            _context.Usuarios.Add(usuario);
            await _context.SaveChangesAsync();

            return RedirectToPage("/Login", new { registrado = true });
        }
    }
}
