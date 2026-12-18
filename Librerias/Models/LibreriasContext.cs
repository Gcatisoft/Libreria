using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;


namespace Librerias.Models
{
    public partial class LibreriasContext : DbContext, IDataProtectionKeyContext
    {
        public LibreriasContext()
        {
        }

        public LibreriasContext(DbContextOptions<LibreriasContext> options)
            : base(options)
        {
        }
         
       

       
        public virtual DbSet<Usuarios> Usuarios { get; set; }
        public  virtual DbSet<Articulos> Articulos { get; set; }

        public virtual DbSet<Precios> Precios { get; set; }
        public virtual DbSet<Pedido> Pedido { get; set; }
        public virtual DbSet<PedidoDetalle> PedidoDetalles { get; set; }
        public DbSet<Alumno> Alumnos { get; set; }
        public DbSet<PedidoAlumnos> PedidoAlumnos { get; set; }
        public DbSet<AlumnoContacto> AlumnosContacto { get; set; }
        public DbSet<Sugerencia> Sugerencias { get; set; }

        /// <summary>Llaves que firman las sesiones y los enlaces a las familias (las maneja ASP.NET).</summary>
        public DbSet<DataProtectionKey> DataProtectionKeys { get; set; }


         


    }
}
