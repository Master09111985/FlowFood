using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace FlowFood.Models.Dtos
{
    public class ReporteNominaDto
    {
        public int EmpleadoId { get; set; }
        public string NombreEmpleado { get; set; }
        public decimal SalarioSemanal { get; set; }
        public decimal PagoPorMinuto { get; set; }
        public int TotalMinutosTrabajados { get; set; }
        public int MinutosIncidenciasPagadas { get; set; } // Permiso c/goce + Vacaciones
        public int MinutosRetardo { get; set; }
        public decimal DescuentoRetardos { get; set; }
        public decimal PrimaVacacional { get; set; }       // 25% extra si marcó el check
        public decimal TotalAPagar { get; set; }
        public int TotalAsistencias { get; set; }
        public List<IncidenciaResumenDto> Incidencias { get; set; } = new();
    }

    public class IncidenciaResumenDto
    {
        public int Id { get; set; }
        public int TipoIncidencia { get; set; }
        public string NombreTipo { get; set; }
        public DateTime FechaInicio { get; set; }
        public DateTime FechaFin { get; set; }
        public int DiasAplicados { get; set; } // Sin contar domingos
        public bool PagarPrimaVacacional { get; set; }
        public string? FolioImss { get; set; }
        public string? Comentarios { get; set; }
    }

    public class CrearIncidenciaDto
    {
        [Required]
        public int EmpleadoId { get; set; }
        [Required]
        public DateTime FechaInicio { get; set; }
        [Required]
        public DateTime FechaFin { get; set; }
        [Required]
        [Range(1, 5)]
        public int TipoIncidencia { get; set; } // 1:Permiso c/goce, 2:Sin goce, 3:Incapacidad, 4:Vacaciones, 5:Falta
        public bool PagarPrimaVacacional { get; set; } = false;
        public string? FolioImss { get; set; }
        public string? Comentarios { get; set; }
    }
}