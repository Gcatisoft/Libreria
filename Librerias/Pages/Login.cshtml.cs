using Librerias.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace Librerias.Pages
{
    public class LoginModel : PageModel
    {
        [BindProperty]
        public string Email { get; set; }
        [BindProperty]
        public string Password { get; set; }
        [BindProperty(SupportsGet = true)]
        public string ReturnUrl { get; set; }
        [BindProperty(SupportsGet = true)]
        public bool Registrado { get; set; }

        public string Mensaje { get; set; }
        private readonly LibreriasContext _context;

        public LoginModel(LibreriasContext context)
        {
            _context = context;
        }

        public IActionResult OnGet()
        {
            if (User.Identity.IsAuthenticated)
                return RedirectToPage("/Index");
            return Page();
        }

        public async Task<IActionResult> OnGetLogout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToPage("/Login");
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
            {
                Mensaje = "Completá tu email y tu clave.";
                return Page();
            }

            var email = Email.Trim().ToLower();
            var hash = EncodePasswordToBase64(Password);
            var usuario = await _context.Usuarios
                .FirstOrDefaultAsync(p => p.Email.ToLower() == email && p.Clave == hash);

            if (usuario == null)
            {
                Mensaje = "El email o la clave no son correctos.";
                return Page();
            }
            if (usuario.Borrado)
            {
                Mensaje = "Tu usuario está deshabilitado. Comunicate con el administrador.";
                return Page();
            }

            await SignInUser(usuario);
            if (!string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
                return LocalRedirect(ReturnUrl);
            return RedirectToPage("/Index");
        }

        public static string EncodePasswordToBase64(string password)
        {
            byte[] bytes = Encoding.Unicode.GetBytes(password);
            byte[] inArray = SHA1.HashData(bytes);
            return Convert.ToBase64String(inArray);
        }

        private async Task SignInUser(Models.Usuarios user)
        {
            var nombre = $"{user.Nombre} {user.Apellido}".Trim();
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, user.Id.ToString()),
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim("Mail", user.Email ?? ""),
                new Claim("IdUsuario", user.Id.ToString()),
                new Claim("Admin", user.Admin.ToString()),
                new Claim("NombreCompleto", nombre)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true });
        }
    }
}
