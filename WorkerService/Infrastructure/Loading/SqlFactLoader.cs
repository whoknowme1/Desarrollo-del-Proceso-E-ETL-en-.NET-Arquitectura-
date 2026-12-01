
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using DataOpinionsExtractor.Application.Interfaces;
using DataOpinionsExtractor.Domain;

namespace DataOpinionsExtractor.Infrastructure.Loading;

public class SqlFactLoader : IFactLoader
{
    private readonly string _connectionString;

    public SqlFactLoader(IConfiguration configuration)
    {
        _connectionString = configuration
            .GetConnectionString("SourceDatabase")
            ?? throw new InvalidOperationException( "No se encontró la cadena de conexión.");
    }

    public async Task<List<FactOpinion>> ExtractAsync(
        CancellationToken cancellationToken)
    {
        var opiniones = new List<FactOpinion>();

        const string query = """
            ;WITH Opiniones AS
            (
                SELECT
                    'Redes sociales' AS Canal,
                    id_comment AS id_origen,
                    id_cliente,
                    id_producto,
                    id_fuente,
                    id_clasificacion,
                    fecha,
                    comentario,
                    CAST(NULL AS TINYINT) AS puntuacion
                FROM dbo.Social_comments

                UNION ALL

                SELECT
                    'Encuestas',
                    id_opinion,
                    id_cliente,
                    id_producto,
                    id_fuente,
                    id_clasificacion,
                    fecha,
                    comentario,
                    puntuacion
                FROM dbo.Surveys

                UNION ALL

                SELECT
                    'Resenas web',
                    id_review,
                    id_cliente,
                    id_producto,
                    id_fuente,
                    id_clasificacion,
                    fecha,
                    comentario,
                    puntuacion
                FROM dbo.Web_reviews
            ),
            Datos AS
            (
                SELECT
                    d.fecha_key,
                    p.producto_key,
                    c.cliente_key,
                    f.fuente_key,
                    ca.canal_key,
                    s.sentimiento_key,
                    e.evento_key,
                    o.id_origen,
                    CAST(o.puntuacion AS TINYINT) AS puntuacion,
                    CAST(
                        CASE WHEN s.nombre = 'Positiva'
                             THEN 1 ELSE 0
                        END AS BIT
                    ) AS es_satisfecho,
                    o.comentario
                FROM Opiniones o
                INNER JOIN dw.DIM_FECHA d
                    ON o.fecha = d.fecha
                INNER JOIN dw.DIM_PRODUCTO p
                    ON o.id_producto = p.id_producto
                INNER JOIN dw.DIM_CLIENTE c
                    ON o.id_cliente = c.id_cliente
                INNER JOIN dw.DIM_FUENTE f
                    ON o.id_fuente = f.id_fuente
                INNER JOIN dw.DIM_CANAL ca
                    ON o.Canal = ca.nombre
                INNER JOIN dw.DIM_SENTIMIENTO s
                    ON o.id_clasificacion = s.id_clasificacion
                OUTER APPLY
                (
                    SELECT TOP 1 evento_key
                    FROM dw.DIM_EVENTO
                    WHERE o.fecha BETWEEN fecha_inicio
                        AND ISNULL(fecha_fin, fecha_inicio)
                    ORDER BY fecha_inicio DESC, evento_key
                ) e
            )
            SELECT d.*
            FROM Datos d
            LEFT JOIN dw.FACT_OPINION fact
                ON d.canal_key = fact.canal_key
                AND d.id_origen = fact.id_origen
            WHERE fact.opinion_key IS NULL
            OR EXISTS
            (
                SELECT
                    d.fecha_key,
                    d.producto_key,
                    d.cliente_key,
                    d.fuente_key,
                    d.sentimiento_key,
                    d.evento_key,
                    d.puntuacion,
                    d.es_satisfecho,
                    d.comentario

                EXCEPT

                SELECT
                    fact.fecha_key,
                    fact.producto_key,
                    fact.cliente_key,
                    fact.fuente_key,
                    fact.sentimiento_key,
                    fact.evento_key,
                    fact.puntuacion,
                    fact.es_satisfecho,
                    fact.comentario
            );
            """;

        await using var connection = new SqlConnection(_connectionString);

        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(query, connection);

        command.CommandTimeout = 120;

        await using var reader =  await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            opiniones.Add(new FactOpinion
            {
                FechaKey = reader.GetInt32(0),
                ProductoKey = reader.GetInt32(1),
                ClienteKey = reader.GetInt32(2),
                FuenteKey = reader.GetInt32(3),
                CanalKey = reader.GetInt32(4),
                SentimientoKey = reader.GetInt32(5),

                EventoKey = reader.IsDBNull(6)
                    ? null : reader.GetInt32(6),

                IdOrigen = reader.GetInt32(7),

                Puntuacion = reader.IsDBNull(8)
                    ? null : reader.GetByte(8),

                EsSatisfecho = reader.GetBoolean(9),

                Comentario = reader.IsDBNull(10)
                    ? null : reader.GetString(10)
            });
        }

        return opiniones;
    }

    private static DataTable ConvertToDataTable(
        List<FactOpinion> opiniones)
    {
        var table = new DataTable();

        table.Columns.Add("fecha_key", typeof(int));
        table.Columns.Add("producto_key", typeof(int));
        table.Columns.Add("cliente_key", typeof(int));
        table.Columns.Add("fuente_key", typeof(int));
        table.Columns.Add("canal_key", typeof(int));
        table.Columns.Add("sentimiento_key", typeof(int));
        table.Columns.Add("evento_key", typeof(int));
        table.Columns.Add("id_origen", typeof(int));
        table.Columns.Add("puntuacion", typeof(byte));
        table.Columns.Add("es_satisfecho", typeof(bool));
        table.Columns.Add("comentario", typeof(string));

        foreach (var opinion in opiniones)
        {
            table.Rows.Add(
                opinion.FechaKey,
                opinion.ProductoKey,
                opinion.ClienteKey,
                opinion.FuenteKey,
                opinion.CanalKey,
                opinion.SentimientoKey,
                (object?)opinion.EventoKey ?? DBNull.Value,
                opinion.IdOrigen,
                (object?)opinion.Puntuacion ?? DBNull.Value,
                opinion.EsSatisfecho,
                (object?)opinion.Comentario ?? DBNull.Value
            );
        }

        return table;
    }

    public async Task<(int Insertados, int Actualizados)> LoadAsync(
        List<FactOpinion> opiniones,
        CancellationToken cancellationToken)
    {
        if (opiniones.Count == 0)
            return (0, 0);

        using var table = ConvertToDataTable(opiniones);

        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand( "dw.SP_Cargar_FACT_OPINION", connection);

        command.CommandType = CommandType.StoredProcedure;
        command.CommandTimeout = 120;

        var parameter = new SqlParameter(  "@Opiniones", SqlDbType.Structured)
        {
            TypeName = "dw.TVP_FACT_OPINION",
            Value = table
        };

        command.Parameters.Add(parameter);

        await using var reader =  await command.ExecuteReaderAsync(cancellationToken);

        if (await reader.ReadAsync(cancellationToken))
        {
            return (
                reader.GetInt32(0),
                reader.GetInt32(1)
            );
        }

        throw new InvalidOperationException(
            "El procedimiento no devolvió los resultados de carga.");
    }
}
