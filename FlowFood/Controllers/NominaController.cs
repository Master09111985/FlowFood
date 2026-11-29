using FlowFood.Models;
using FlowFood.Models.Dtos;
using FlowFood.Repositorio.IRepositorio;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FlowFood.Controllers
{
  [Route("flowfood/[controller]")]
  [ApiController]
  public class NominaController : ControllerBase
  {
    private readonly INominaRepositorio _nominaRepo;

    public NominaController(INominaRepositorio nominaRepo)
    {
      _nominaRepo = nominaRepo;
    }

    [HttpPost("Generar")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GenerarNomina([FromBody] RangoFechaDto fechas)
    {
      if (fechas == null || fechas.FechaInicio > fechas.FechaFin)
      {
        return BadRequest(new { Mensaje = "El rango de fechas seleccionado no es válido." });
      }

      var resultado = await _nominaRepo.GenerarReporteNominaAsync(fechas.FechaInicio, fechas.FechaFin);

      return Ok(resultado);
    }

    [HttpPost("Incidencias")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CrearIncidencia([FromBody] CrearIncidenciaDto dto)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        if (dto.FechaInicio.Date > dto.FechaFin.Date)
            return BadRequest(new { Mensaje = "La fecha de inicio no puede ser mayor a la fecha fin." });

        var nueva = new Incidencia
        {
            EmpleadoId = dto.EmpleadoId,
            FechaInicio = dto.FechaInicio.Date,
            FechaFin = dto.FechaFin.Date,
            TipoIncidencia = dto.TipoIncidencia,
            PagarPrimaVacacional = dto.TipoIncidencia == 4 && dto.PagarPrimaVacacional,
            FolioImss = dto.TipoIncidencia == 3 ? dto.FolioImss : null,
            Comentarios = dto.Comentarios,
            FechaRegistro = DateTime.UtcNow.AddHours(-6) // Hora Aguascalientes
        };

        var creada = await _nominaRepo.CrearIncidenciaAsync(nueva);
        return Ok(creada);
    }

    [HttpDelete("Incidencias/{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EliminarIncidencia(int id)
    {
        var eliminada = await _nominaRepo.EliminarIncidenciaAsync(id);
        if (!eliminada) return NotFound(new { Mensaje = "Incidencia no encontrada." });

        return Ok(new { Mensaje = "Incidencia eliminada correctamente." });
    }
  }
}
