using DafPms.Modules.Platform.Features;

namespace DafPms.Modules.Platform.Data;

internal sealed class LocalCodes(bool development, string root) : ICodeDelivery
{
    public bool Available => development;

    public async Task DeliverAsync(string email, string code, bool verification, CancellationToken ct)
    {
        if (!Available)
        {
            throw new InvalidOperationException("Code delivery is disabled.");
        }

        if (string.IsNullOrEmpty(root) || !Path.IsPathFullyQualified(root))
        {
            throw new IOException("Local application data is unavailable.");
        }

        var folder = Directory.CreateDirectory(Path.Combine(root, "DAF-PMS", "pickup"));
        var purpose = verification ? "verify" : "reset";
        var file = Path.Combine(folder.FullName, $"{purpose}-{Guid.NewGuid():N}.txt");
        await using var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(code), ct);
    }
}
