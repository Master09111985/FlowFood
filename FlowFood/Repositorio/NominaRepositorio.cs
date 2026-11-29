using FlowFood.Data;
using FlowFood.Models;
using FlowFood.Models.Dtos;
using FlowFood.Repositorio.IRepositorio;
using Microsoft.EntityFrameworkCore;

namespace FlowFood.Repositorio
{
    public class NominaRepositorio : INominaRepositorio
    {
        private readonly DataContext _context;

        // 48 horas a la semana (6 días de 8 horas) = 2880 minutos
        private const decimal MINUTOS_SEMANALES_BASE = 2880m;
        private const int MINUTOS_JORNADA_DIARIA = 480; // 8 horas por día
        private static readonly TimeSpan HORA_ENTRADA_OFICIAL = new TimeSpan(8, 0, 0); // 8:00 AM

        public NominaRepositorio(DataContext context)
        {
            _context = context;
        }

        public async Task<List<ReporteNominaDto>> GenerarReporteNominaAsync(DateTime fechaInicio, DateTime fechaFin)
        {
            var reporte = new List<ReporteNominaDto>();
            var inicioDia = fechaInicio.Date;
            var finDia = fechaFin.Date;
            var finAjustado = finDia.AddDays(1).AddTicks(-1);

            var empleados = await _context.Empleados.Where(e => e.Estado).ToListAsync();

            var asistencias = await _context.Asistencias
                .Where(a => a.FechaHora >= inicioDia && a.FechaHora <= finAjustado)
                .ToListAsync();

            // Traemos incidencias que se traslapen con el rango de la nómina
            var incidencias = await _context.Incidencias
                .Where(i => i.FechaInicio.Date <= finDia && i.FechaFin.Date >= inicioDia)
                .ToListAsync();

            foreach (var empleado in empleados)
            {
                var asistenciasEmpleado = asistencias
                    .Where(a => a.EmpleadoId == empleado.Id)
                    .OrderBy(a => a.FechaHora)
                    .ToList();

                var incidenciasEmpleado = incidencias
                    .Where(i => i.EmpleadoId == empleado.Id)
                    .ToList();

                int totalMinutosTrabajados = 0;
                int totalMinutosIncidenciasPagadas = 0;
                int totalMinutosRetardo = 0;
                int diasConPrimaVacacional = 0;

                // Conjunto de fechas cubiertas por alguna incidencia para evitar doble pago
                var fechasConIncidencia = new HashSet<DateTime>();
                var resumenIncidencias = new List<IncidenciaResumenDto>();

                // 1. Procesamos Incidencias dentro del periodo (excluyendo domingos)
                foreach (var inc in incidenciasEmpleado)
                {
                    var desde = inc.FechaInicio.Date < inicioDia ? inicioDia : inc.FechaInicio.Date;
                    var hasta = inc.FechaFin.Date > finDia ? finDia : inc.FechaFin.Date;
                    int diasAplicados = 0;

                    for (var dia = desde; dia <= hasta; dia = dia.AddDays(1))
                    {
                        if (dia.DayOfWeek == DayOfWeek.Sunday) continue; // Domingo es descanso fijo

                        fechasConIncidencia.Add(dia);
                        diasAplicados++;

                        // Tipo 1 (Permiso con goce) y Tipo 4 (Vacaciones) pagan jornada completa (480 min)
                        if (inc.TipoIncidencia == 1 || inc.TipoIncidencia == 4)
                        {
                            totalMinutosIncidenciasPagadas += MINUTOS_JORNADA_DIARIA;
                        }

                        if (inc.TipoIncidencia == 4 && inc.PagarPrimaVacacional)
                        {
                            diasConPrimaVacacional++;
                        }
                    }

                    if (diasAplicados > 0)
                    {
                        resumenIncidencias.Add(new IncidenciaResumenDto
                        {
                            Id = inc.Id,
                            TipoIncidencia = inc.TipoIncidencia,
                            NombreTipo = ObtenerNombreTipoIncidencia(inc.TipoIncidencia),
                            FechaInicio = inc.FechaInicio,
                            FechaFin = inc.FechaFin,
                            DiasAplicados = diasAplicados,
                            PagarPrimaVacacional = inc.PagarPrimaVacacional,
                            FolioImss = inc.FolioImss,
                            Comentarios = inc.Comentarios
                        });
                    }
                }

                // 2. Procesamos Asistencias (checadas)
                var porDias = asistenciasEmpleado.GroupBy(a => a.FechaHora.Date);

                foreach (var dia in porDias)
                {
                    // Si el día ya tiene una incidencia registrada, no duplicamos cálculo
                    if (fechasConIncidencia.Contains(dia.Key)) continue;

                    var checadas = dia.ToList();
                    var entrada = checadas.FirstOrDefault(c => c.TipoChecada == 1);
                    var entradaComida = checadas.FirstOrDefault(c => c.TipoChecada == 2);
                    var salidaComida = checadas.FirstOrDefault(c => c.TipoChecada == 3);
                    var salida = checadas.FirstOrDefault(c => c.TipoChecada == 4);

                    if (entrada == null) continue;

                    DateTime horaOficialDia = dia.Key.Add(HORA_ENTRADA_OFICIAL);

                    int retardoDia = 0;
                    if (entrada.FechaHora > horaOficialDia)
                    {
                        retardoDia = (int)Math.Floor((entrada.FechaHora - horaOficialDia).TotalMinutes);
                        totalMinutosRetardo += retardoDia;
                    }

                    DateTime inicioEfectivo = entrada.FechaHora < horaOficialDia ? horaOficialDia : entrada.FechaHora;
                    int minutosDia = 0;

                    if (entradaComida != null && entradaComida.FechaHora > inicioEfectivo)
                    {
                        minutosDia += (int)Math.Floor((entradaComida.FechaHora - inicioEfectivo).TotalMinutes);
                    }

                    if (salidaComida != null && salida != null && salida.FechaHora > salidaComida.FechaHora)
                    {
                        minutosDia += (int)Math.Floor((salida.FechaHora - salidaComida.FechaHora).TotalMinutes);
                    }
                    else if (entradaComida == null && salidaComida == null && salida != null && salida.FechaHora > inicioEfectivo)
                    {
                        minutosDia += (int)Math.Floor((salida.FechaHora - inicioEfectivo).TotalMinutes);
                    }

                    int maximoPermitidoDia = Math.Max(0, MINUTOS_JORNADA_DIARIA - retardoDia);
                    if (minutosDia > maximoPermitidoDia)
                    {
                        minutosDia = maximoPermitidoDia;
                    }

                    totalMinutosTrabajados += minutosDia;
                }

                // Incluimos al empleado si trabajó, tuvo retardo o tuvo alguna incidencia en el periodo
                if (totalMinutosTrabajados > 0 || totalMinutosIncidenciasPagadas > 0 || totalMinutosRetardo > 0 || resumenIncidencias.Any())
                {
                    decimal pagoPorMinuto = empleado.SalarioSemanal / MINUTOS_SEMANALES_BASE;
                    decimal descuentoPorRetardos = Math.Round(totalMinutosRetardo * pagoPorMinuto, 2);

                    // Prima vacacional = 25% del salario de los días de vacaciones con el check activo
                    decimal primaVacacional = Math.Round(diasConPrimaVacacional * MINUTOS_JORNADA_DIARIA * pagoPorMinuto * 0.25m, 2);

                    decimal pagoBase = Math.Round((totalMinutosTrabajados + totalMinutosIncidenciasPagadas) * pagoPorMinuto, 2);
                    decimal totalAPagar = pagoBase + primaVacacional;

                    reporte.Add(new ReporteNominaDto
                    {
                        EmpleadoId = empleado.Id,
                        NombreEmpleado = empleado.Nombre,
                        SalarioSemanal = empleado.SalarioSemanal,
                        PagoPorMinuto = Math.Round(pagoPorMinuto, 4),
                        TotalMinutosTrabajados = totalMinutosTrabajados,
                        MinutosIncidenciasPagadas = totalMinutosIncidenciasPagadas,
                        MinutosRetardo = totalMinutosRetardo,
                        DescuentoRetardos = descuentoPorRetardos,
                        PrimaVacacional = primaVacacional,
                        TotalAPagar = totalAPagar,
                        TotalAsistencias = asistenciasEmpleado.Count,
                        Incidencias = resumenIncidencias
                    });
                }
            }

            return reporte.OrderBy(r => r.NombreEmpleado).ToList();
        }

        public async Task<Incidencia> CrearIncidenciaAsync(Incidencia incidencia)
        {
            await _context.Incidencias.AddAsync(incidencia);
            await _context.SaveChangesAsync();
            return incidencia;
        }

        public async Task<bool> EliminarIncidenciaAsync(int id)
        {
            var inc = await _context.Incidencias.FindAsync(id);
            if (inc == null) return false;

            _context.Incidencias.Remove(inc);
            return await _context.SaveChangesAsync() > 0;
        }

        private static string ObtenerNombreTipoIncidencia(int tipo) => tipo switch
        {
            1 => "Permiso c/goce",
            2 => "Permiso s/goce",
            3 => "Incapacidad",
            4 => "Vacaciones",
            5 => "Falta",
            _ => "Otra"
        };
    }
}