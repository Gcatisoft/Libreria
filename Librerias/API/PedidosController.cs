using Librerias.Models;
using Librerias.Utilidades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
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
        private readonly IDataProtectionProvider _dp;

        public PedidosController(LibreriasContext context, IWebHostEnvironment env, IConfiguration config, IDataProtectionProvider dp)
        {
            _context = context;
            _env = env;
            _config = config;
            _dp = dp;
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
            data.Alumnos ??= new List<AlumnoDTO>();
            if (data.Alumnos.Count > 0)
            {
                var errores = ListaAlumnos.Validar(data.Alumnos);
                if (errores.Count > 0)
                    return BadRequest(new { message = "Revisá la lista de alumnos:\n" + string.Join("\n", errores) });
                if (data.Alumnos.Count != data.CantidadAlumnos)
                    return BadRequest(new { message = $"Cargaste {data.Alumnos.Count} alumnos en la lista pero la cantidad de alumnos es {data.CantidadAlumnos}." });
            }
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
                _context.AlumnosContacto.RemoveRange(_context.AlumnosContacto.Where(a => a.IdPedido == pedido.Id));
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

            for (int i = 0; i < data.Alumnos.Count; i++)
                _context.AlumnosContacto.Add(new AlumnoContacto
                {
                    IdPedido = pedido.Id,
                    NumeroAlumno = i + 1,
                    Nombre = data.Alumnos[i].Nombre,
                    Email = data.Alumnos[i].Email,
                    Whatsapp = data.Alumnos[i].Whatsapp
                });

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

            var reparto = await _context.PedidoAlumnos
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
            var contactos = await _context.AlumnosContacto.Where(a => a.IdPedido == id).ToDictionaryAsync(a => a.NumeroAlumno);
            var alumnos = reparto.Select(a =>
            {
                var c = contactos.GetValueOrDefault(a.numero);
                return new { a.numero, a.monto, a.articulos, nombre = c?.Nombre, email = c?.Email, whatsapp = c?.Whatsapp };
            }).ToList();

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

        // ---------------- Lista de alumnos ----------------

        /// <summary>Lee una planilla (.xlsx) o CSV con los alumnos y la devuelve para revisarla antes de guardar.</summary>
        [HttpPost("alumnos/importar")]
        [RequestSizeLimit(3 * 1024 * 1024)]
        public IActionResult ImportarAlumnos(IFormFile archivo)
        {
            if (archivo == null || archivo.Length == 0)
                return BadRequest(new { message = "Elegí una planilla." });
            try
            {
                using var st = archivo.OpenReadStream();
                var alumnos = ListaAlumnos.Importar(st, archivo.FileName);
                if (alumnos.Count == 0)
                    return BadRequest(new { message = "La planilla no tiene alumnos. Poné un alumno por fila: nombre, mail y WhatsApp." });
                if (alumnos.Count > ListaAlumnos.Maximo)
                    return BadRequest(new { message = $"La planilla tiene más de {ListaAlumnos.Maximo} alumnos." });
                return Ok(new { alumnos });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception)
            {
                return BadRequest(new { message = "No se pudo leer la planilla. Guardala como Excel (.xlsx) o CSV y probá de nuevo." });
            }
        }

        /// <summary>Planilla modelo para completar con los alumnos.</summary>
        [HttpGet("alumnos/plantilla")]
        public IActionResult PlantillaAlumnos() =>
            File(ListaAlumnos.Plantilla(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Alumnos-modelo.xlsx");

        /// <summary>Dibujo ("e3", "a1"...) de la hoja n segun lo elegido en la ventana del PDF.</summary>
        private static string FondoDe(string hojas, int n)
        {
            var partes = (hojas ?? "").Split(',');
            return n >= 1 && n <= partes.Length && partes[n - 1].Trim().Length == 2 ? partes[n - 1].Trim().ToLowerInvariant() : "";
        }

        private string UrlHoja(int pedidoId, int numero, string fondo) =>
            $"{Request.Scheme}://{Request.Host}{Request.PathBase}/hoja/{EnlaceHoja.Crear(_dp, pedidoId, numero, fondo)}";

        /// <summary>
        /// Enlaces publicos a la hoja de cada alumno (para mandarlos por WhatsApp o mail) y
        /// el numero de WhatsApp listo para wa.me.
        /// </summary>
        [HttpPost("{id}/enlaces")]
        public async Task<IActionResult> Enlaces(int id, [FromBody] EnvioRequest data)
        {
            var pedido = await _context.Pedido.Include(p => p.Usuarios).AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
            if (pedido == null) return NotFound(new { message = "El pedido no existe." });
            if (!PuedeVer(pedido)) return Forbid();

            var contactos = await _context.AlumnosContacto.Where(a => a.IdPedido == id).ToDictionaryAsync(a => a.NumeroAlumno);
            var alumnos = Enumerable.Range(1, pedido.CantidadAlumnos).Select(n =>
            {
                var c = contactos.GetValueOrDefault(n);
                return new
                {
                    numero = n,
                    nombre = c?.Nombre,
                    email = c?.Email,
                    whatsapp = c?.Whatsapp,
                    wa = ListaAlumnos.NumeroWhatsapp(c?.Whatsapp),
                    url = UrlHoja(id, n, FondoDe(data?.Hojas, n))
                };
            }).ToList();

            return Ok(new
            {
                nombreLista = pedido.NombreLista,
                escuela = pedido.NombreEscuela,
                aula = pedido.NombreSalita,
                docente = pedido.Usuarios == null ? "" : $"{pedido.Usuarios.Nombre} {pedido.Usuarios.Apellido}".Trim(),
                mailConfigurado = Correo.Configurado(_config),
                alumnos
            });
        }

        /// <summary>Manda por mail a cada familia la hoja de su hijo/a (PDF adjunto y enlace).</summary>
        [HttpPost("{id}/enviarMails")]
        public async Task<IActionResult> EnviarMails(int id, [FromBody] EnvioRequest data)
        {
            if (!Correo.Configurado(_config))
                return BadRequest(new { message = "El envío de mails todavía no está configurado en el sistema. Pedile al administrador que lo active, o mandá los enlaces por WhatsApp." });
            if (data?.Numeros == null || data.Numeros.Count == 0)
                return BadRequest(new { message = "Elegí al menos un alumno." });
            if (data.Numeros.Count > 10)
                return BadRequest(new { message = "Se envían de a 10 mails como máximo por vez." });

            var pedido = await _context.Pedido.Include(p => p.Usuarios).AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
            if (pedido == null) return NotFound(new { message = "El pedido no existe." });
            if (!PuedeVer(pedido)) return Forbid();

            var numeros = data.Numeros.Distinct().ToList();
            var contactos = await _context.AlumnosContacto
                .Where(a => a.IdPedido == id && numeros.Contains(a.NumeroAlumno))
                .ToDictionaryAsync(a => a.NumeroAlumno);
            var logo = await SupabaseStorage.DescargarAsync(_config, pedido.LogoEscuela);
            var docente = pedido.Usuarios == null ? "" : $"{pedido.Usuarios.Nombre} {pedido.Usuarios.Apellido}".Trim();
            string H(string t) => System.Net.WebUtility.HtmlEncode(t ?? "");

            var resultados = new List<object>();
            using var smtp = Correo.Cliente(_config);
            foreach (var n in numeros)
            {
                var c = contactos.GetValueOrDefault(n);
                if (c == null || string.IsNullOrWhiteSpace(c.Email))
                {
                    resultados.Add(new { numero = n, ok = false, error = "No tiene mail cargado." });
                    continue;
                }
                try
                {
                    var fondo = FondoDe(data.Hojas, n);
                    var (pdf, archivo) = await PedidoPdf.GenerarAsync(_context, pedido, new OpcionesPdf
                    {
                        Alumno = n,
                        Resumen = false,
                        Hojas = fondo.Length == 2 ? string.Join(",", Enumerable.Repeat("", n - 1).Append(fondo)) : null,
                        LogoEscuela = logo
                    }, _env.WebRootPath);
                    var url = UrlHoja(id, n, fondo);
                    var aula = string.IsNullOrWhiteSpace(pedido.NombreSalita) ? "" : " de " + H(pedido.NombreSalita);
                    var escuela = string.IsNullOrWhiteSpace(pedido.NombreEscuela) ? "" : " · " + H(pedido.NombreEscuela);
                    var html = $@"<div style=""font-family:Arial,Helvetica,sans-serif;font-size:15px;color:#1f2937;max-width:560px"">
<p>¡Hola, familia de <b>{H(c.Nombre)}</b>!</p>
<p>Les compartimos la <b>lista de útiles</b>{aula}{escuela}.</p>
<p>Va adjunta en PDF. También la pueden ver o descargar desde acá:</p>
<p><a href=""{H(url)}"" style=""display:inline-block;background:#f08a24;color:#fff;text-decoration:none;padding:10px 18px;border-radius:8px;font-weight:bold"">Ver la lista de {H(c.Nombre)}</a></p>
<p>Saludos,<br>{H(string.IsNullOrWhiteSpace(docente) ? "La docente" : docente)}</p>
</div>";
                    await Correo.EnviarAsync(smtp, _config, c.Email, $"Lista de útiles de {c.Nombre} · {pedido.NombreLista}", html,
                                             pedido.Usuarios?.Email, pdf, archivo);
                    resultados.Add(new { numero = n, ok = true, error = (string)null });
                }
                catch (Exception ex)
                {
                    resultados.Add(new { numero = n, ok = false, error = ex is System.Net.Mail.SmtpException ? "El servidor de mail rechazó el envío." : "No se pudo enviar." });
                }
            }
            return Ok(new { resultados });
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
            _context.AlumnosContacto.RemoveRange(_context.AlumnosContacto.Where(a => a.IdPedido == id));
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
            /// <summary>Opcional: nombre y contacto de cada alumno, en orden (alumno 1, 2, ...).</summary>
            public List<AlumnoDTO> Alumnos { get; set; } = new();
        }

        public class EnvioRequest
        {
            /// <summary>Dibujo de cada hoja, como lo arma pdf-fondos.js: "e3,a1,...".</summary>
            public string Hojas { get; set; }
            /// <summary>Alumnos a los que se les manda el mail (de a pocos, para no superar el tiempo de la solicitud).</summary>
            public List<int> Numeros { get; set; } = new();
        }

        public class DetalleDTO
        {
            public string CodigoArticulo { get; set; }
            public int Cantidad { get; set; }
            public decimal Precio { get; set; }
        }
    }
}
