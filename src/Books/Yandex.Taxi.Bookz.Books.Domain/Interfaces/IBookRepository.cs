using Yandex.Taxi.Bookz.Books.Domain.Entities;

namespace Yandex.Taxi.Bookz.Books.Domain.Interfaces;

/// <summary>
/// Persistence abstraction for <see cref="BookEntity"/>. Each method persists changes immediately.
/// </summary>
public interface IBookRepository
{
    Task AddAsync(BookEntity book, CancellationToken cancellationToken = default);

    Task<BookEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookEntity>> GetByOwnerAsync(Guid ownerId, CancellationToken cancellationToken = default);

    Task UpdateAsync(BookEntity book, CancellationToken cancellationToken = default);

    Task DeleteAsync(BookEntity book, CancellationToken cancellationToken = default);
}
