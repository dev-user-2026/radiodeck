using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace RadioDeck.Services.Metadata;

public interface ICoverProvider
{
    Task<Bitmap?> GetCoverAsync(string artist, string title, CancellationToken ct);
}
