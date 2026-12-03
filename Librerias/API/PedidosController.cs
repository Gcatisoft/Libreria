using Librerias.Models;
using Librerias.Utilidades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Librerias.API
{
    [Route("api/pedidos")]
    [Authorize]
    [ApiController]
    public class PedidosController : ControllerBase
    {
        private readonly LibreriasContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _config;

        public PedidosController(LibreriasContext context, IWebHostEnvironment env, IConfiguration config)
        {
            _context = context;
            _env = env;
            _config = config;
        }

        private static readonly string[] tiposLogo = { "image/png", "image/jpeg", "image/webp" };

        /// <summary>Un logo valido es una URL de nuestro Storage dentro de la carpeta escuelas/.</summary>
        private bool LogoValido(string url)
        {
            var prefijo = SupabaseStorage.UrlPublica(_config);
            return prefijo != null && url.StartsWith(prefijo + "escuelas/", StringComparison.OrdinalIgnoreCase) && url.Length <= 500;
        }

        /// <summary>Sube el logo de la escuela y devuelve su URL publica.</summary>
        [HttpPost("logo")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> SubirLogo(IFormFile archivo)
        {
            if (archivo == null || archivo.Length == 0)
                return BadRequest(new { message = "Elegí una imagen." });
            if (Array.IndexOf(tiposLogo, archivo.ContentType) < 0)
                return BadRequest(new { message = "Formato no permitido. Usá JPG, PNG o WEBP." });
            if (archivo.Length > SupabaseStorage.TamanioMaximo)
                return BadRequest(new { message = "La imagen supera los 5 MB." });

            // Se comprueba que sea una imagen de verdad (la misma libreria que arma el PDF tiene que poder leerla).
            try
            {
                using var ms = new System.IO.MemoryStream();
                await archivo.CopyToAsync(ms);
                QuestPDF.Infrastructure.Image.FromBinaryData(ms.ToArray()).Dispose();
            }
            catch (Exception)
            {
                return BadRequest(new { message = "No se pudo leer la imagen. Probá con otro archivo JPG o PNG." });
            }

            try
            {
                var url = await SupabaseStorage.SubirImagenAsync(_config, archivo, "u" + User.IdUsuario(), "escuelas");
                return Ok(new { url });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        private bool PuedeVer(Pedido p) => User.EsAdmin() || p.IdUsuarioCreo == User.IdUsuario();

        /// <summary>Crea (PedidoId = 0) o modifica un pedido y reparte los articulos entre los alumnos.</summary>
        [HttpPost("guardarAlumnos")]
        public async Task<IActionResult> GuardarAlumnos([FromBody] PedidoCompletoRequest data)
        {
            if (data == null)
                return BadRequest(new { message = "Datos no válidos." });
            if (data.Detalles == null || data.Detalles.Count == 0)
                return BadRequest(new { message = "Agregá al menos un artículo." });
            if (data.CantidadAlumnos < 1 || data.CantidadAlumnos > 500)
                return BadRequest(new { message = "La cantidad de alumnos debe estar entre 1 y 500." });
            if (data.CantidadNenes.HasValue && (data.CantidadNenes < 0 || data.CantidadNenes > data.CantidadAlumnos))
                return BadRequest(new { message = "La cantidad de nenes no puede superar la cantidad de alumnos." });
            if (string.IsNullOrWhiteSpace(data.NombreLista))
                return BadRequest(new { message = "Ingresá un nombre para la lista." });
            data.LogoEscuela = string.IsNullOrWhiteSpace(data.LogoEscuela) ? null : data.LogoEscuela.Trim();
            if (data.LogoEscuela != null && !LogoValido(data.LogoEscuela))
                return BadRequest(new { message = "El logo de la escuela no es válido. Volvé a subirlo." });

            // Un docente solo carga pedidos a su nombre; el administrador puede elegir el docente.
            int idUsuario = User.IdUsuario();
            if (User.EsAdmin() && data.IdUsuario.HasValue && data.IdUsuario.Value > 0)
            {
                if (!await _context.Usuarios.AnyAsync(u => u.Id == data.IdUsuario.Value))
                    return BadRequest(new { message = "El docente elegido no existe." });
                idUsuario = data.IdUsuario.Value;
            }

            // Se agrupan los codigos repetidos y se toman los precios vigentes de la base.
            var items = data.Detalles
                .Where(d => !string.IsNullOrWhiteSpace(d.CodigoArticulo) && d.Cantidad > 0)
                .GroupBy(d => d.CodigoArticulo.Trim())
                .Select(g => new { Codigo = g.Key, Cantidad = g.Sum(x => x.Cantidad) })
                .ToList();
            if (items.Count == 0)
                return BadRequest(new { message = "Las cantidades deben ser mayores a cero." });

            var codigos = items.Select(i => i.Codigo).ToList();
            var precios = await _context.Precios.Where(p => codigos.Contains(p.Codigo))
                .ToDictionaryAsync(p => p.Codigo, p => p.Precio);
            var faltantes = codigos.Where(c => !precios.ContainsKey(c)).ToList();
            if (faltantes.Count > 0)
                return BadRequest(new { message = "Estos artículos no tienen precio cargado: " + string.Join(", ", faltantes) });

            await using var tx = await _context.Database.BeginTransactionAsync();

            Pedido pedido;
            if (data.PedidoId > 0)
            {
                pedido = await _context.Pedido.FirstOrDefaultAsync(p => p.Id == data.PedidoId);
                if (pedido == null) return NotFound(new { message = "El pedido no existe." });
                if (!PuedeVer(pedido)) return Forbid();

                _context.PedidoAlumnos.RemoveRange(_context.PedidoAlumnos.Where(a => a.IdPedido == pedido.Id));
                _context.PedidoDetalles.RemoveRange(_context.PedidoDetalles.Where(d => d.IdPedido == pedido.Id));
                if (User.EsAdmin()) pedido.IdUsuarioCreo = idUsuario;
            }
            else
            {
                pedido = new Pedido { Fecha = DateTime.Now, IdUsuarioCreo = idUsuario };
                _context.Pedido.Add(pedido);
            }

            pedido.NombreLista = data.NombreLista.Trim();
            pedido.CantidadAlumnos = data.CantidadAlumnos;
            pedido.CantidadNenes = data.CantidadNenes;
            pedido.NombreEscuela = data.NombreEscuela?.Trim();
            pedido.NombreSalita = data.NombreSalita?.Trim();
            pedido.Observaciones = data.Observaciones?.Trim();
            pedido.LogoEscuela = data.LogoEscuela;
            pedido.ImporteTotal = items.Sum(i => i.Cantidad * precios[i.Codigo]);
            await _context.SaveChangesAsync();

            foreach (var it in items)
            {
                _context.PedidoDetalles.Add(new PedidoDetalle
                {
                    IdPedido = pedido.Id,
                    CodigoArticulo = it.Codigo,
                    Cantidad = it.Cantidad,
                    Precio = precios[it.Codigo]
                });
            }

            // Reparto: primero una base igual para todos y los restos a quien menos acumula.
            var alumnos = Enumerable.Range(1, data.CantidadAlumnos)
                .Select(id => new AsignacionAlumno { AlumnoId = id })
                .ToList();

            foreach (var it in items.OrderByDescending(i => precios[i.Codigo]))
            {
                var precio = precios[it.Codigo];
                int basePorAlumno = it.Cantidad / data.CantidadAlumnos;
                int resto = it.Cantidad % data.CantidadAlumnos;

                if (basePorAlumno > 0)
                    foreach (var a in alumnos)
                        a.Agregar(it.Codigo, basePorAlumno, precio);

                if (resto > 0)
                {
                    var pq = new PriorityQueue<int, decimal>();
                    for (int idx = 0; idx < alumnos.Count; idx++)
                        pq.Enqueue(idx, alumnos[idx].TotalValor);
                    for (int k = 0; k < resto; k++)
                    {
                        pq.TryDequeue(out int idxMin, out _);
                        alumnos[idxMin].Agregar(it.Codigo, 1, precio);
                        pq.Enqueue(idxMin, alumnos[idxMin].TotalValor);
                    }
                }
            }

            foreach (var a in alumnos)
                foreach (var kv in a.CantidadesPorItem)
                    _context.PedidoAlumnos.Add(new PedidoAlumnos
                    {
                        NumeroAlumno = a.AlumnoId,
                        IdPedido = pedido.Id,
                        CodigoArticulo = kv.Key,
                        Cantidad = kv.Value,
                        Precio = precios[kv.Key]
                    });

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            return Ok(new { message = "Pedido guardado correctamente.", pedidoId = pedido.Id });
        }

        [HttpGet("detalle/{id}")]
        public async Task<IActionResult> ObtenerDetallePedido(int id)
        {
            var pedido = await _context.Pedido.Include(p => p.Usuarios).FirstOrDefaultAsync(p => p.Id == id);
            if (pedido == null) return NotFound(new { message = "El pedido no existe." });
            if (!PuedeVer(pedido)) return Forbid();

            var detalles = await (from d in _context.PedidoDetalles
                                  where d.IdPedido == id
                                  join a in _context.Articulos on d.CodigoArticulo equals a.Codigo into arts
                                  from a in arts.DefaultIfEmpty()
                                  orderby a.Descripcion
                                  select new
                                  {
                                      codigoArticulo = d.CodigoArticulo,
                                      cantidad = d.Cantidad,
                                      precio = d.Precio,
                                      subtotal = d.Cantidad * d.Precio,
                                      imagen = a != null ? a.Imagen : null,
                                      categoria = a != null ? a.Categoria : null,
                                      nombreArticulo = a != null ? a.Descripcion : d.CodigoArticulo
                                  }).ToListAsync();

            var alumnos = await _context.PedidoAlumnos
                .Where(g => g.IdPedido == id)
                .GroupBy(g => g.NumeroAlumno)
                .Select(grp => new
                {
                    numero = grp.Key,
                    monto = grp.Sum(x => x.Cantidad * x.Precio),
                    articulos = grp.Sum(x => x.Cantidad)
                })
                .OrderBy(a => a.numero)
                .ToListAsync();

            return Ok(new
            {
                id = pedido.Id,
                nombreLista = pedido.NombreLista,
                fecha = pedido.Fecha,
                cantidadAlumnos = pedido.CantidadAlumnos,
                cantidadNenes = pedido.CantidadNenes,
                importeTotal = pedido.ImporteTotal,
                idUsuario = pedido.IdUsuarioCreo,
                docente = pedido.Usuarios == null ? "" : $"{pedido.Usuarios.Nombre} {pedido.Usuarios.Apellido}".Trim(),
                nombreEscuela = pedido.NombreEscuela,
                nombreSalita = pedido.NombreSalita,
                observaciones = pedido.Observaciones,
                logoEscuela = pedido.LogoEscuela,
                detalles,
                alumnos
            });
        }

        /// <summary>PDF del pedido (resumen + hoja por alumno con fondos de nene/nena).</summary>
        [HttpGet("{id}/pdf")]
        public async Task<IActionResult> Pdf(int id, int? nenes, int fondoNene = 0, int fondoNena = 0,
                                             bool resumen = true, int? alumno = null, bool descargar = false, string hojas = null)
        {
            var pedido = await _context.Pedido.Include(p => p.Usuarios).AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
            if (pedido == null) return NotFound(new { message = "El pedido no existe." });
            if (!PuedeVer(pedido)) return Forbid();

            var (pdf, archivo) = await PedidoPdf.GenerarAsync(_context, pedido, new OpcionesPdf
            {
                Nenes = nenes,
                FondoNene = fondoNene,
                FondoNena = fondoNena,
                Resumen = resumen,
                Alumno = alumno,
                Hojas = hojas,
                LogoEscuela = await SupabaseStorage.DescargarAsync(_config, pedido.LogoEscuela)
            }, _env.WebRootPath);

            if (descargar) return File(pdf, "application/pdf", archivo);
            Response.Headers["Content-Disposition"] = $"inline; filename=\"{archivo}\"";
            return File(pdf, "application/pdf");
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Eliminar(int id)
        {
            var pedido = await _context.Pedido.FirstOrDefaultAsync(p => p.Id == id);
            if (pedido == null) return NotFound(new { message = "El pedido no existe." });
            if (!PuedeVer(pedido)) return Forbid();

            await using var tx = await _context.Database.BeginTransactionAsync();
            _context.PedidoAlumnos.RemoveRange(_context.PedidoAlumnos.Where(a => a.IdPedido == id));
            _context.PedidoDetalles.RemoveRange(_context.PedidoDetalles.Where(d => d.IdPedido == id));
            _context.Pedido.Remove(pedido);
            await _context.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new { message = "Pedido eliminado." });
        }

        public class PedidoCompletoRequest
        {
            public int PedidoId { get; set; }
            public string NombreLista { get; set; }
            public int CantidadAlumnos { get; set; }
            public int? IdUsuario { get; set; }
            public int? CantidadNenes { get; set; }
            public string NombreEscuela { get; set; }
            public string NombreSalita { get; set; }
            public string Observaciones { get; set; }
            public string LogoEscuela { get; set; }
            public List<DetalleDTO> Detalles { get; set; } = new();
        }

        public class DetalleDTO
        {
            public string CodigoArticulo { get; set; }
            public int Cantidad { get; set; }
            public decimal Precio { get; set; }
        }
    }
}
