using System.Threading;
using System.Threading.Tasks;

namespace RadioDeck.Services.Metadata;

public record TrackResult(string Title, string? CoverUrl = null, bool IsBreak = false);

public interface ITrackSource
{
    int Rank { get; }
    Task<TrackResult?> FetchAsync(string url, string? stationName, CancellationToken ct);
}
