using System;
using System.ComponentModel.DataAnnotations;

namespace Librerias.Models
{
    /// <summary>Datos del formulario de usuario (registro, alta y edicion).</summary>
    public class UsuarioInput
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Ingresá el nombre.")]
        [StringLength(100)]
        public string Nombre { get; set; }

        [Required(ErrorMessage = "Ingresá el apellido.")]
        [StringLength(100)]
        public string Apellido { get; set; }

        [Required(ErrorMessage = "Ingresá el email.")]
        [EmailAddress(ErrorMessage = "El email no es válido.")]
        [StringLength(150)]
        public string Email { get; set; }

        [StringLength(50)]
        [Display(Name = "DNI")]
        public string Dni { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Fecha de nacimiento")]
        public DateTime? FechaNacimiento { get; set; }

        [StringLength(100, MinimumLength = 6, ErrorMessage = "La clave debe tener al menos 6 caracteres.")]
        [DataType(DataType.Password)]
        public string Clave { get; set; }

        [DataType(DataType.Password)]
        [Compare(nameof(Clave), ErrorMessage = "Las claves no coinciden.")]
        [Display(Name = "Repetir clave")]
        public string RepetirClave { get; set; }

        public bool Admin { get; set; }

        public static UsuarioInput Desde(Usuarios u) => new UsuarioInput
        {
            Id = u.Id,
            Nombre = u.Nombre,
            Apellido = u.Apellido,
            Email = u.Email,
            Dni = u.Dni,
            FechaNacimiento = u.FechaNacimiento,
            Admin = u.Admin
        };

        public void CopiarA(Usuarios u)
        {
            u.Nombre = Nombre?.Trim();
            u.Apellido = Apellido?.Trim();
            u.Email = Email?.Trim().ToLower();
            u.Dni = Dni?.Trim();
            u.FechaNacimiento = FechaNacimiento;
        }
    }
}
