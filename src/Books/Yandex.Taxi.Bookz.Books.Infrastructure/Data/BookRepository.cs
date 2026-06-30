using Microsoft.EntityFrameworkCore;
using Yandex.Taxi.Bookz.Books.Domain.Entities;
using Yandex.Taxi.Bookz.Books.Domain.Interfaces;

namespace Yandex.Taxi.Bookz.Books.Infrastructure.Data;

public sealed class BookRepository(BooksDbContext context) : IBookRepository
{
    public async Task AddAsync(BookEntity book, CancellationToken cancellationToken = default)
    {
        context.Books.Add(book);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<BookEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Books.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<BookEntity>> GetByOwnerAsync(Guid ownerId, CancellationToken cancellationToken = default)
    {
        return await context.Books
            .AsNoTracking()
            .Where(b => b.OwnerId == ownerId)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task UpdateAsync(BookEntity book, CancellationToken cancellationToken = default)
    {
        context.Books.Update(book);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(BookEntity book, CancellationToken cancellationToken = default)
    {
        context.Books.Remove(book);
        await context.SaveChangesAsync(cancellationToken);
    }
}
