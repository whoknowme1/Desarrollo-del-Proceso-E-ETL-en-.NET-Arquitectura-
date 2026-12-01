using DataOpinionsExtractor.Application.Services;

namespace DataOpinionsExtractor;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly ExtractionService _extractionService;
    private readonly DimensionLoadService _dimensionLoadService;
    private readonly FactLoadService _factLoadService;
    private readonly IHostApplicationLifetime _lifetime;

    public Worker( ILogger<Worker> logger,
        ExtractionService extractionService,
        DimensionLoadService dimensionLoadService,
        FactLoadService factLoadService,
        IHostApplicationLifetime lifetime)
    {
        _logger = logger;
        _extractionService = extractionService;
        _dimensionLoadService = dimensionLoadService;
        _factLoadService = factLoadService;
        _lifetime = lifetime;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        try
        {
            _logger.LogInformation(  "========== FASE 1: EXTRACCION ==========");

            var results = await _extractionService
                .RunAsync(stoppingToken);

            if (results.Any(r => !r.Success))
            {
                _logger.LogError("La extraccion contiene errores. Se cancela la carga.");

                Environment.ExitCode = 1;
                return;
            }

            _logger.LogInformation( "========== FASE 2: CARGA DE DIMENSIONES ==========");

            bool dimensionSuccess = await _dimensionLoadService
                .RunAsync(stoppingToken);

            if (!dimensionSuccess)
            {
                _logger.LogError( "La carga de dimensiones contiene errores. Se cancela la carga de hechos.");

                Environment.ExitCode = 1;
                return;
            }

            _logger.LogInformation( "========== FASE 3: CARGA DE HECHOS ==========");

            bool factSuccess = await _factLoadService
                .LoadAsync(stoppingToken);

            Environment.ExitCode = factSuccess ? 0 : 1;

            if (factSuccess)
            {
                _logger.LogInformation( "Proceso ETL finalizado correctamente.");
            }
            else
            {
                _logger.LogError("El proceso ETL finalizo con errores en la carga de hechos.");
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Proceso ETL cancelado.");
            Environment.ExitCode = 1;
        }
        catch (Exception ex)
        {
            _logger.LogCritical(  ex, "Error no controlado en el proceso ETL.");

            Environment.ExitCode = 1;
        }
        finally
        {
            _lifetime.StopApplication();
        }
    }
}