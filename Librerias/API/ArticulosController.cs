using Microsoft.AspNetCore.Authorization;
using Librerias.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.Linq;
using Librerias.Utilidades;
using static Librerias.API.PedidosController;

namespace Librerias.API
{
    [Route("api/[controller]")]
    [Authorize]
    [ApiController]
    public class ArticulosController : ControllerBase
    {
        private readonly LibreriasContext _context;
        private readonly IConfiguration _config;

        public ArticulosController(LibreriasContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        /// <summary>Sube la foto de un articulo a Supabase Storage y devuelve la URL publica.</summary>
        [HttpPost("imagen")]
        [Authorize(Policy = "Admin")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> SubirImagen(IFormFile archivo, [FromForm] string codigo)
        {
            try
            {
                var url = await Utilidades.SupabaseStorage.SubirImagenAsync(_config, archivo, codigo);
                return Ok(new { url });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }


        public class PrecioTango
        {
            public string Codigo { get; set; }
            public decimal Precio { get; set; }
        }

        public class PreciosTangoRequest
        {
            /// <summary>true: solo informa qué cambiaría, sin guardar nada.</summary>
            public bool Probar { get; set; }
            public List<PrecioTango> Precios { get; set; } = new();
        }

        /// <summary>
        /// Actualiza los precios con la lista de Tango. Solo toca la tabla Precios de los artículos que ya
        /// están en el catálogo: no crea artículos ni cambia nombres, categorías o fotos. Los pedidos
        /// guardados conservan su precio, porque lo tienen copiado en el detalle.
        /// </summary>
        [AllowAnonymous]
        [ClaveSincronizacion]
        [HttpPost("precios")]
        [RequestSizeLimit(5 * 1024 * 1024)]
        public async Task<IActionResult> ActualizarPrecios([FromBody] PreciosTangoRequest data)
        {
            if (data?.Precios == null || data.Precios.Count == 0)
                return BadRequest(new { message = "No llegó ningún precio." });

            var nuevos = new Dictionary<string, decimal>();
            foreach (var p in data.Precios)
            {
                var codigo = p?.Codigo?.Trim();
                if (string.IsNullOrEmpty(codigo) || p.Precio < 0 || p.Precio > 99999999)
                    return BadRequest(new { message = $"Precio no válido (artículo {codigo})." });
                // La columna guarda 2 decimales: redondeando aca, un precio igual no figura como cambio.
                if (!nuevos.TryAdd(codigo, Math.Round(p.Precio, 2, MidpointRounding.AwayFromZero)))
                    return BadRequest(new { message = $"El artículo {codigo} vino repetido." });
            }

            var articulos = await _context.Articulos.AsNoTracking().Where(a => a.Activo)
                .Select(a => new { a.Codigo, a.Descripcion }).ToListAsync();
            var actuales = await _context.Precios.ToDictionaryAsync(p => p.Codigo);

            var cambios = new List<object>();
            var noEncontrados = new List<object>();
            var sinPrecio = new List<object>();
            int iguales = 0;
            foreach (var a in articulos)
            {
                if (!nuevos.TryGetValue(a.Codigo.Trim(), out var precio))
                {
                    noEncontrados.Add(new { codigo = a.Codigo, descripcion = a.Descripcion });
                    continue;
                }
                if (precio == 0)   // en Tango no tiene precio: se deja el que estaba
                {
                    sinPrecio.Add(new { codigo = a.Codigo, descripcion = a.Descripcion });
                    continue;
                }
                actuales.TryGetValue(a.Codigo, out var actual);
                if (actual != null && actual.Precio == precio)
                {
                    iguales++;
                    continue;
                }
                cambios.Add(new { codigo = a.Codigo, descripcion = a.Descripcion, antes = actual?.Precio, ahora = precio });
                if (data.Probar) continue;
                if (actual == null)
                    _context.Precios.Add(new Precios { Codigo = a.Codigo, Precio = precio });
                else
                    actual.Precio = precio;
            }

            if (!data.Probar)
                await _context.SaveChangesAsync();   // una sola transacción: se guardan todos o ninguno

            return Ok(new { probar = data.Probar, articulos = articulos.Count, iguales, cambios, noEncontrados, sinPrecio });
        }

        public class ArticuloTango
        {
            public string Codigo { get; set; }
            public string Descripcion { get; set; }
            public string Categoria { get; set; }
            public decimal Precio { get; set; }
        }

        public class CatalogoTangoRequest
        {
            /// <summary>true: solo informa qué cambiaría, sin guardar nada.</summary>
            public bool Probar { get; set; }
            /// <summary>true: guarda aunque haya muchas bajas o muchos precios que cambian al doble o a la mitad.</summary>
            public bool Forzar { get; set; }
            /// <summary>Todos los artículos clasificados de Tango, no solo los que cambiaron.</summary>
            public List<ArticuloTango> Articulos { get; set; } = new();
        }

        private static string Limpiar(string texto, int largo)
        {
            if (string.IsNullOrWhiteSpace(texto)) return "";
            var t = string.Join(' ', texto.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            return t.Length > largo ? t[..largo].TrimEnd() : t;
        }

        /// <summary>
        /// Deja el catálogo igual a Tango: da de alta los artículos nuevos, actualiza nombre, categoría y
        /// precio, y oculta los que ya no están (no los borra, para que los pedidos viejos los sigan
        /// mostrando). Si un artículo oculto vuelve a aparecer en Tango, se reactiva. No toca las fotos.
        /// Un cambio de código en Tango llega como un alta del código nuevo y una baja del viejo.
        /// </summary>
        [AllowAnonymous]
        [ClaveSincronizacion]
        [HttpPost("catalogo")]
        [RequestSizeLimit(20 * 1024 * 1024)]
        public async Task<IActionResult> SincronizarCatalogo([FromBody] CatalogoTangoRequest data)
        {
            if (data?.Articulos == null || data.Articulos.Count == 0)
                return BadRequest(new { message = "No llegó ningún artículo." });

            var tango = new Dictionary<string, ArticuloTango>(StringComparer.Ordinal);
            foreach (var a in data.Articulos)
            {
                var codigo = a?.Codigo?.Trim();
                if (string.IsNullOrEmpty(codigo) || codigo.Length > 50)
                    return BadRequest(new { message = $"Código no válido ({codigo})." });
                if (a.Precio < 0 || a.Precio > 99999999)
                    return BadRequest(new { message = $"Precio no válido (artículo {codigo})." });
                var desc = Limpiar(a.Descripcion, 255);
                if (desc == "")
                    return BadRequest(new { message = $"El artículo {codigo} vino sin nombre." });
                var item = new ArticuloTango
                {
                    Codigo = codigo,
                    Descripcion = desc,
                    Categoria = Limpiar(a.Categoria, 100),
                    Precio = Math.Round(a.Precio, 2, MidpointRounding.AwayFromZero)
                };
                if (!tango.TryAdd(codigo, item))
                    return BadRequest(new { message = $"El artículo {codigo} vino repetido." });
            }

            var articulos = await _context.Articulos.ToListAsync();
            var precios = await _context.Precios.ToDictionaryAsync(p => p.Codigo.Trim());
            var porCodigo = new Dictionary<string, Models.Articulos>(StringComparer.Ordinal);
            foreach (var a in articulos)
                porCodigo.TryAdd(a.Codigo.Trim(), a);
            var activosAntes = articulos.Count(a => a.Activo);
            var categoriasApp = articulos.Where(a => a.Activo && !string.IsNullOrEmpty(a.Categoria))
                .Select(a => a.Categoria.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var altas = new List<object>();
            var sinPrecio = new List<object>();
            var bajas = new List<object>();
            var reactivados = new List<object>();
            var cambiosNombre = new List<object>();
            var cambiosCategoria = new List<object>();
            var cambiosPrecio = new List<object>();
            int iguales = 0, saltos = 0;

            void FijarPrecio(string codigo, decimal precio)
            {
                if (precio <= 0) return;   // en Tango no tiene precio: se deja el que estaba
                if (precios.TryGetValue(codigo, out var actual))
                    actual.Precio = precio;
                else
                {
                    var nuevo = new Precios { Codigo = codigo, Precio = precio };
                    precios[codigo] = nuevo;
                    _context.Precios.Add(nuevo);
                }
            }

            foreach (var t in tango.Values)
            {
                if (!porCodigo.TryGetValue(t.Codigo, out var art))
                {
                    if (t.Precio <= 0)   // sin precio en Tango no se ofrece; entra solo cuando lo tenga
                    {
                        sinPrecio.Add(new { codigo = t.Codigo, descripcion = t.Descripcion, categoria = t.Categoria });
                        continue;
                    }
                    altas.Add(new { codigo = t.Codigo, descripcion = t.Descripcion, categoria = t.Categoria, precio = t.Precio });
                    _context.Articulos.Add(new Models.Articulos
                    {
                        Codigo = t.Codigo, Descripcion = t.Descripcion,
                        Categoria = t.Categoria == "" ? null : t.Categoria, Activo = true
                    });
                    FijarPrecio(t.Codigo, t.Precio);
                    continue;
                }

                bool cambio = false;
                if (!art.Activo)
                {
                    reactivados.Add(new { codigo = t.Codigo, descripcion = t.Descripcion });
                    art.Activo = true;
                    cambio = true;
                }
                if (Limpiar(art.Descripcion, 255) != t.Descripcion)
                {
                    cambiosNombre.Add(new { codigo = t.Codigo, antes = art.Descripcion, ahora = t.Descripcion });
                    art.Descripcion = t.Descripcion;
                    cambio = true;
                }
                if (t.Categoria != "" && !string.Equals(art.Categoria?.Trim(), t.Categoria, StringComparison.Ordinal))
                {
                    cambiosCategoria.Add(new { codigo = t.Codigo, descripcion = t.Descripcion, antes = art.Categoria, ahora = t.Categoria });
                    art.Categoria = t.Categoria;
                    cambio = true;
                }
                precios.TryGetValue(t.Codigo, out var precioActual);
                if (t.Precio > 0 && precioActual?.Precio != t.Precio)
                {
                    cambiosPrecio.Add(new { codigo = t.Codigo, descripcion = t.Descripcion, antes = precioActual?.Precio, ahora = t.Precio });
                    if (precioActual?.Precio > 0 && (t.Precio >= precioActual.Precio * 2 || t.Precio * 2 <= precioActual.Precio))
                        saltos++;
                    FijarPrecio(t.Codigo, t.Precio);
                    cambio = true;
                }
                if (!cambio) iguales++;
            }

            foreach (var art in articulos)
            {
                if (!art.Activo || tango.ContainsKey(art.Codigo.Trim())) continue;
                bajas.Add(new { codigo = art.Codigo, descripcion = art.Descripcion, categoria = art.Categoria });
                art.Activo = false;
            }

            var categoriasNuevas = tango.Values.Select(t => t.Categoria)
                .Where(c => c != "" && !categoriasApp.Contains(c))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c).ToList();

            // Muchas bajas juntas suelen ser un error de la consulta en Tango, no artículos borrados.
            var maxBajas = Math.Max(30, activosAntes / 10);
            string bloqueo = null;
            if (!data.Forzar && bajas.Count > maxBajas)
                bloqueo = $"Se darían de baja {bajas.Count} artículos (el máximo automático es {maxBajas}). No se guardó nada.";
            else if (!data.Forzar && saltos > 50)
                bloqueo = $"{saltos} precios cambian al doble o a la mitad. No se guardó nada.";

            bool guardado = false;
            if (!data.Probar && bloqueo == null)
            {
                await _context.SaveChangesAsync();   // una sola transacción: se guarda todo o nada
                guardado = true;
            }

            return Ok(new
            {
                probar = data.Probar, guardado, bloqueo, maxBajas,
                enTango = tango.Count, iguales,
                altas, sinPrecio, bajas, reactivados, cambiosNombre, cambiosCategoria, cambiosPrecio, categoriasNuevas
            });
        }

        // Entrada del SincronizadorTangoLibrerias anterior. Crea artículos y pisa nombres y categorías:
        // para actualizar precios usar "precios". Antes no pedía ninguna clave.
        [AllowAnonymous]
        [ClaveSincronizacion]
        [HttpPost("multiple")]
        public IActionResult GuardarArticulos(List<Articulos> ListaArticulos)
        {
            bool Error = false;
            List<string> errores=new List<string>();
            if (ListaArticulos == null)
                return BadRequest("Datos no válidos.");

            
            foreach (Articulos art in ListaArticulos) {
                try
                {
                    //Reviso que exista el producto
                    var existe = _context.Articulos.Where(g => g.Codigo == art.Codigo).FirstOrDefault();
                    if (existe == null)
                    {
                        //INSERTO
                        _context.Articulos.Add(art);
                    }
                    else
                    {
                        //MODIFICO
                        existe.Categoria = art.Categoria;
                        existe.Descripcion=art.Descripcion;
                        _context.Attach(existe).State = EntityState.Modified;
                    }
                    _context.SaveChanges();


                    //Aplico lo mismo con el precio
                    var existePrecio = _context.Precios.Where(g => g.Codigo == art.Codigo).FirstOrDefault();
                    if (existePrecio == null)
                    {
                        Precios prec = new Precios();
                        prec.Codigo = art.Codigo;
                        prec.Precio = art.Precio;
                        //INSERTO
                        _context.Precios.Add(prec);
                    }
                    else
                    {
                        //MODIFICO
                        existePrecio.Precio = art.Precio;
                        _context.Attach(existePrecio).State = EntityState.Modified;
                    }
                    _context.SaveChanges();
                }
                catch (Exception ex) {
                    Error = true;
                    errores.Add($"articulo:{art.Codigo} Error:{ex.Message}");

                } 
                
            }


            if (Error == false) {
                return Ok(new
                {
                    message = "Productos y Precios"
                });
            }
            else {
                return BadRequest(new
                {
                    message = string.Join(" | ", errores) 
                });
            }
        }
    }
}
