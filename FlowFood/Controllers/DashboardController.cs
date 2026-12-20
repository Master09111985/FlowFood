using FlowFood.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FlowFood.Controllers
{
    [Route("flowfood/[controller]")]
    [ApiController]
    public class DashboardController : ControllerBase
    {
        private readonly DataContext _db;

        public DashboardController(DataContext db)
        {
            _db = db;
        }

        [HttpGet("resumen")]
        public async Task<IActionResult> GetResumen([FromQuery] DateTime? inicio, [FromQuery] DateTime? fin)
        {
            // Fechas por defecto: hoy en hora local de Aguascalientes (UTC-6)
            var hoyLocal = DateTime.UtcNow.AddHours(-6).Date;
            var fechaInicioLocal = (inicio ?? hoyLocal).Date;
            var fechaFinLocal = (fin ?? hoyLocal).Date;

            // Convertimos el rango local a UTC para consultar SQL Server con precisión
            var inicioUtc = fechaInicioLocal.AddHours(6);
            var finUtc = fechaFinLocal.AddDays(1).AddHours(6);

            // 1. Catálogo de métodos de pago
            var metodos = await _db.MetodosPago.ToListAsync();
            int idEfectivo = metodos.FirstOrDefault(m => m.Nombre.Contains("efectivo", StringComparison.OrdinalIgnoreCase))?.Id ?? 1;
            int idTarjeta = metodos.FirstOrDefault(m => m.Nombre.Contains("tarjeta", StringComparison.OrdinalIgnoreCase))?.Id ?? 2;
            int idTransferencia = metodos.FirstOrDefault(m => m.Nombre.Contains("transferencia", StringComparison.OrdinalIgnoreCase))?.Id ?? 3;

            // 2. Movimientos de caja en el rango
            var movimientos = await _db.MovimientosCaja
                .Where(m => m.Fecha >= inicioUtc && m.Fecha < finUtc)
                .ToListAsync();

            var entradas = movimientos.Where(m => m.TipoMovimiento == 1).ToList();
            var salidas = movimientos.Where(m => m.TipoMovimiento == 2).ToList();

            decimal ventasEfectivo = entradas.Where(m => m.MetodoPagoId == idEfectivo).Sum(m => m.Monto);
            decimal ventasTarjeta = entradas.Where(m => m.MetodoPagoId == idTarjeta).Sum(m => m.Monto);
            decimal ventasTransferencia = entradas.Where(m => m.MetodoPagoId == idTransferencia).Sum(m => m.Monto);
            decimal ventaTotal = ventasEfectivo + ventasTarjeta + ventasTransferencia;
            decimal pagosProveedores = salidas.Sum(m => m.Monto);

            // 3. Comandas pagadas en el rango (para canales y top platillos)
            var comandasPagadas = await _db.Comandas
                .Include(c => c.Detalles)
                    .ThenInclude(d => d.Platillo)
                .Where(c => c.Estatus == 3 && c.FechaRegistro >= inicioUtc && c.FechaRegistro < finUtc)
                .ToListAsync();

            int totalComandas = comandasPagadas.Count;
            decimal ticketPromedio = totalComandas > 0 ? ventaTotal / totalComandas : 0;

            // 4. Ventas agrupadas por día (para la gráfica de barras)
            var ventasPorDia = entradas
                .GroupBy(m => m.Fecha.AddHours(-6).Date)
                .OrderBy(g => g.Key)
                .Select(g => new
                {
                    Fecha = g.Key.ToString("dd/MM"),
                    Efectivo = g.Where(m => m.MetodoPagoId == idEfectivo).Sum(m => m.Monto),
                    Tarjeta = g.Where(m => m.MetodoPagoId == idTarjeta).Sum(m => m.Monto),
                    Transferencia = g.Where(m => m.MetodoPagoId == idTransferencia).Sum(m => m.Monto),
                    Total = g.Sum(m => m.Monto)
                })
                .ToList();

            // 5. Ventas por canal (TipoPedido)
            var nombresCanal = new Dictionary<int, string>
            {
                { 1, "Local" }, { 2, "Para Llevar" }, { 3, "Domicilio" }, { 4, "Agendado" }, { 5, "Plataforma" }
            };

            var ventasPorCanal = comandasPagadas
                .GroupBy(c => c.TipoPedido)
                .Select(g => new
                {
                    Canal = nombresCanal.ContainsKey(g.Key) ? nombresCanal[g.Key] : "Otro",
                    Cantidad = g.Count(),
                    Total = g.Sum(c => c.Total)
                })
                .OrderByDescending(x => x.Total)
                .ToList();

            // 6. Top 5 platillos más vendidos
            var topPlatillos = comandasPagadas
                .SelectMany(c => c.Detalles)
                .GroupBy(d => d.Platillo?.Nombre ?? $"Platillo #{d.PlatilloId}")
                .Select(g => new
                {
                    Nombre = g.Key,
                    Cantidad = g.Sum(d => d.Cantidad),
                    Total = g.Sum(d => d.Subtotal)
                })
                .OrderByDescending(x => x.Cantidad)
                .Take(5)
                .ToList();

            // 7. Cortes de caja en el rango
            var cortes = await _db.CajaTurnos
                .Where(t => t.FechaApertura >= inicioUtc && t.FechaApertura < finUtc)
                .OrderByDescending(t => t.FechaApertura)
                .Select(t => new
                {
                    t.Id,
                    t.FechaApertura,
                    t.FechaCierre,
                    t.FondoInicial,
                    t.EfectivoCalculado,
                    t.EfectivoReportado,
                    t.Diferencia,
                    t.EstaAbierta
                })
                .ToListAsync();

            // 8. Detalle de pagos electrónicos (Tarjeta y Transferencia) para conciliar contra el banco
            var pagosElectronicos = entradas
                .Where(m => m.MetodoPagoId == idTarjeta || m.MetodoPagoId == idTransferencia)
                .OrderByDescending(m => m.Fecha)
                .Select(m => new
                {
                    m.ComandaId,
                    Fecha = m.Fecha.AddHours(-6),
                    Metodo = m.MetodoPagoId == idTarjeta ? "Tarjeta" : "Transferencia",
                    m.Monto
                })
                .ToList();

            return Ok(new
            {
                Kpis = new
                {
                    VentaTotal = ventaTotal,
                    VentasEfectivo = ventasEfectivo,
                    VentasTarjeta = ventasTarjeta,
                    VentasTransferencia = ventasTransferencia,
                    PagosProveedores = pagosProveedores,
                    EfectivoNeto = ventasEfectivo - pagosProveedores,
                    TotalComandas = totalComandas,
                    TicketPromedio = ticketPromedio,
                    DiferenciaAcumulada = cortes.Sum(c => c.Diferencia)
                },
                VentasPorDia = ventasPorDia,
                VentasPorCanal = ventasPorCanal,
                TopPlatillos = topPlatillos,
                Cortes = cortes,
                PagosElectronicos = pagosElectronicos
            });
        }
    }
}