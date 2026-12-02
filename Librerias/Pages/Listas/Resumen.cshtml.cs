using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Librerias.Pages.Listas
{
    // El resumen ahora es el paso 2 de Listas/Create; se mantiene la ruta para enlaces viejos.
    public class ResumenModel : PageModel
    {
        public IActionResult OnGet() => RedirectToPage("./Create");
    }
}
