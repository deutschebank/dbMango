using Rms.Risk.Mango.Controllers;
using Rms.Risk.Mango.Interfaces;
using Rms.Service.Bootstrap.Security;

namespace Rms.Risk.Mango.Services;

public sealed class FileDownloadService(
    ITempFileStorage storage,
    IPasswordManager passwords,
    ISingleUseTokenService tokens) : IFileDownloadService
{
    public async Task<IPreparedFileDownload> Prepare(ReadOnlyMemory<byte> content, string fileName, CancellationToken token = default)
    {
        var path = storage.GetTempFileName(nameof(FileDownloadService));
        try
        {
            await File.WriteAllBytesAsync(path, content, token);
            return new PreparedDownload(DownloadController.GetDownloadLink(passwords, tokens, path, fileName), path);
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    private sealed class PreparedDownload(string url, string path) : IPreparedFileDownload
    {
        public string Url => url;
        public void Dispose() => File.Delete(path);
    }
}
