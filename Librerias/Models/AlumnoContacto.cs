using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Librerias.Models
{
    /// <summary>
    /// Alumno de una lista con el contacto de su familia. NumeroAlumno es el mismo de
    /// PedidoAlumnos, asi la hoja N° n sale con el nombre del alumno n.
    /// </summary>
    [Table("PedidoAlumnoContacto")]
    public class AlumnoContacto
    {
        [Key]
        public int Id { get; set; }
        public int IdPedido { get; set; }
        public int NumeroAlumno { get; set; }
        public string Nombre { get; set; }
        public string Email { get; set; }
        public string Whatsapp { get; set; }
    }
}
