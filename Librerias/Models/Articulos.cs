using System.ComponentModel.DataAnnotations.Schema;

namespace Librerias.Models
{
    public class Articulos
    {
        public int ID { get; set; }
        public string Codigo { get; set; }
        public string Descripcion { get; set; }
        public string Categoria { get; set; }

        [NotMapped]
        public decimal Precio { get; set; }
        public string Imagen { get; set; }

        /// <summary>
        /// false: el artículo ya no está en Tango (se borró, se inhabilitó o salió de la clasificación).
        /// No se ofrece para pedidos nuevos, pero los pedidos viejos lo siguen mostrando con su nombre.
        /// </summary>
        public bool Activo { get; set; } = true;
    }
}