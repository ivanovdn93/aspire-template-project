using Div.Files.Domain.Entities;

namespace Div.Files.Domain.Interfaces;

public interface IFileRepository
{
    Task<FileEntity> AddAsync(FileEntity file, CancellationToken cancellationToken = default);
    Task<FileEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<FileEntity?> GetByIdAsyncReadOnly(Guid id, CancellationToken cancellationToken = default);
    Task<FileEntity?> GetTextFileBySourceAsync(Guid sourceFileId, CancellationToken cancellationToken = default);
    Task<IEnumerable<FileEntity>> GetAllAsync(CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
