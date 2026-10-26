namespace Rms.Risk.Mango.Interfaces;

public interface IPreparedFileDownload : IDisposable
{
    string Url { get; }
}

public interface IFileDownloadService
{
    Task<IPreparedFileDownload> Prepare(ReadOnlyMemory<byte> content, string fileName, CancellationToken token = default);
}
