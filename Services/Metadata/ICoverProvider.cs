using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace RadioDeck.Services.Metadata;

public interface ICoverProvider
{
    Task<Bitmap?> GetCoverAsync(TrackResult track, CancellationToken ct);
}
