using System.Collections.Concurrent;
using Div.Files.Domain.Exceptions;
using Div.Files.Domain.Interfaces;

namespace Div.Files.Tests.TestInfrastructure;

internal sealed class InMemoryFileStorage : IFileStorage
{
    private readonly ConcurrentDictionary<string, byte[]> _storage = new(StringComparer.OrdinalIgnoreCase);

    public Task<string> UploadAsync(Stream content, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        using var memory = new MemoryStream();
        content.CopyTo(memory);
        _storage[fileName] = memory.ToArray();
        return Task.FromResult(fileName);
    }

    public Task<Stream> DownloadAsync(string storedName, CancellationToken cancellationToken = default)
    {
        if (!_storage.TryGetValue(storedName, out var bytes))
        {
            throw new StorageException($"File '{storedName}' not found in in-memory storage.");
        }

        var copy = new MemoryStream(bytes, writable: false);
        return Task.FromResult<Stream>(copy);
    }

    public Task DeleteAsync(string storedName, CancellationToken cancellationToken = default)
    {
        _storage.TryRemove(storedName, out _);
        return Task.CompletedTask;
    }

    public bool Contains(string storedName) => _storage.ContainsKey(storedName);
}
