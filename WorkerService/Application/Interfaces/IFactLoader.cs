using DataOpinionsExtractor.Domain;

namespace DataOpinionsExtractor.Application.Interfaces;

public interface IFactLoader
{
    Task<List<FactOpinion>> ExtractAsync( CancellationToken cancellationToken);

    Task<(int Insertados, int Actualizados)> LoadAsync(List<FactOpinion> opiniones, CancellationToken cancellationToken);
}