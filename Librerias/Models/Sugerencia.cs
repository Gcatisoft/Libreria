using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Librerias.Models
{
    /// <summary>Mensaje del buzón de sugerencias. Fecha se guarda en UTC.</summary>
    [Table("Sugerencias")]
    public class Sugerencia
    {
        [Key]
        public int Id { get; set; }
        public int IdUsuario { get; set; }
        public string Texto { get; set; }
        public DateTime Fecha { get; set; }
        public bool Leida { get; set; }
    }
}
