namespace DataOpinionsExtractor.Domain;

public class FactOpinion
{
    public int FechaKey { get; set; }
    public int ProductoKey { get; set; }
    public int ClienteKey { get; set; }
    public int FuenteKey { get; set; }
    public int CanalKey { get; set; }
    public int SentimientoKey { get; set; }
    public int? EventoKey { get; set; }
    public int IdOrigen { get; set; }
    public byte? Puntuacion { get; set; }
    public bool EsSatisfecho { get; set; }
    public string? Comentario { get; set; }
}