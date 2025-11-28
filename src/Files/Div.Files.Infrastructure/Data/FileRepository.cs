using Div.Files.Domain.Entities;
using Div.Files.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace Div.Files.Infrastructure.Data;

public sealed class FileRepository(FileDbContext context) : IFileRepository
{
    public Task<FileEntity> AddAsync(FileEntity file, CancellationToken cancellationToken = default)
    {
        context.Files.Add(file);
        return Task.FromResult(file);
    }

    public async Task<FileEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Files.FindAsync([id], cancellationToken);
    }

    public async Task<FileEntity?> GetByIdAsyncReadOnly(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Files
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == id, cancellationToken);
    }

    public async Task<FileEntity?> GetTextFileBySourceAsync(Guid sourceFileId, CancellationToken cancellationToken = default)
    {
        return await context.Files
            .AsNoTracking()
            .Where(f => f.SourceFileId == sourceFileId && f.MimeType == "text/plain")
            .OrderByDescending(f => f.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IEnumerable<FileEntity>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await context.Files.ToListAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var file = await GetByIdAsync(id, cancellationToken);
        if (file != null)
        {
            context.Files.Remove(file);
        }
    }
}
