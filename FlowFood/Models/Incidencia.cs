using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FlowFood.Models
{
    public class Incidencia
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int EmpleadoId { get; set; }

        [ForeignKey("EmpleadoId")]
        public Empleado Empleado { get; set; }

        [Required]
        public DateTime FechaInicio { get; set; }

        [Required]
        public DateTime FechaFin { get; set; }

        [Required]
        // 1 = Permiso con goce, 2 = Permiso sin goce, 3 = Incapacidad, 4 = Vacaciones, 5 = Falta
        public int TipoIncidencia { get; set; }

        public bool PagarPrimaVacacional { get; set; } = false;

        public string? FolioImss { get; set; }

        public string? Comentarios { get; set; }

        public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;
    }
}