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

            var articulos = await _context.Articulos.AsNoTracking()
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
