using System.Diagnostics;
using Microsoft.Extensions.Logging;
using DataOpinionsExtractor.Application.Interfaces;

namespace DataOpinionsExtractor.Application.Services;

public class FactLoadService
{
    private readonly IFactLoader _factLoader;
    private readonly ILogger<FactLoadService> _logger;

    public FactLoadService( IFactLoader factLoader,
        ILogger<FactLoadService> logger)
    {
        _factLoader = factLoader;
        _logger = logger;
    }

    public async Task<bool> LoadAsync( CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            _logger.LogInformation(  "Iniciando carga de FACT_OPINION");

            var opiniones = await _factLoader.ExtractAsync(cancellationToken);

            _logger.LogInformation( "Registros nuevos o modificados: {Count}",
                opiniones.Count);

            if (opiniones.Count == 0)
            {
                _logger.LogInformation( "No existen registros pendientes de carga.");

                return true;
            }

            var resultado = await _factLoader .LoadAsync(opiniones, cancellationToken);

            stopwatch.Stop();

            _logger.LogInformation( "========== RESUMEN CARGA FACT ==========");

            _logger.LogInformation( "Tabla: FACT_OPINION");

            _logger.LogInformation( "Registros extraidos: {Count}",opiniones.Count);

            _logger.LogInformation( "Registros insertados: {Count}", resultado.Insertados);

            _logger.LogInformation( "Registros actualizados: {Count}", resultado.Actualizados);

            _logger.LogInformation( "Tiempo total: {Tiempo} ms", stopwatch.ElapsedMilliseconds);

            _logger.LogInformation("Carga de FACT_OPINION completada correctamente.");

            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError( ex, "Error durante la carga de FACT_OPINION");

            return false;
        }
    }
}