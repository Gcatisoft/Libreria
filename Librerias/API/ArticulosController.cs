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


        // Lo usa el SincronizadorTangoLibrerias, que no tiene login
        [AllowAnonymous]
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
