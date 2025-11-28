using Div.Files.Domain.Entities;
using Div.Files.Infrastructure.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Div.Files.Tests.IntegrationTests;

public class FileRepositoryTests
{
    [Fact]
    public async Task AddAsync_ShouldPersistFile()
    {
        var (repository, context) = CreateRepository();
        await using var _ = context;

        var file = new FileEntity
        {
            Id = Guid.NewGuid(),
            OriginalName = "report.pdf",
            StoredName = "stored-report.pdf",
            BucketName = "bucket",
            MimeType = "application/pdf",
            UploadedBy = Guid.NewGuid(),
            Size = 1234,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await repository.AddAsync(file);
        await context.SaveChangesAsync();
        var fetched = await repository.GetByIdAsync(file.Id);

        fetched.Should().NotBeNull();
        fetched!.OriginalName.Should().Be("report.pdf");
        fetched.StoredName.Should().Be("stored-report.pdf");
    }

    [Fact]
    public async Task GetTextFileBySourceAsync_ShouldReturnNewestTextFile()
    {
        var (repository, context) = CreateRepository();
        await using var _ = context;

        var sourceId = Guid.NewGuid();
        var older = new FileEntity
        {
            Id = Guid.NewGuid(),
            OriginalName = "scan-old.txt",
            StoredName = "scan-old.txt",
            BucketName = "bucket",
            MimeType = "text/plain",
            SourceFileId = sourceId,
            UploadedBy = Guid.NewGuid(),
            Size = 10,
            CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-10)
        };
        var newer = new FileEntity
        {
            Id = Guid.NewGuid(),
            OriginalName = "scan-new.txt",
            StoredName = "scan-new.txt",
            BucketName = "bucket",
            MimeType = "text/plain",
            SourceFileId = sourceId,
            UploadedBy = Guid.NewGuid(),
            Size = 15,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await repository.AddAsync(older);
        await context.SaveChangesAsync();
        await repository.AddAsync(newer);
        await context.SaveChangesAsync();

        var cached = await repository.GetTextFileBySourceAsync(sourceId);

        cached.Should().NotBeNull();
        cached!.Id.Should().Be(newer.Id);
    }

    [Fact]
    public async Task DeleteAsync_ShouldRemoveEntity()
    {
        var (repository, context) = CreateRepository();
        await using var _ = context;

        var file = new FileEntity
        {
            Id = Guid.NewGuid(),
            OriginalName = "delete-me.txt",
            StoredName = "delete-me.txt",
            BucketName = "bucket",
            MimeType = "text/plain",
            UploadedBy = Guid.NewGuid(),
            Size = 50,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await repository.AddAsync(file);
        await context.SaveChangesAsync();
        await repository.DeleteAsync(file.Id);
        await context.SaveChangesAsync();

        var fetched = await repository.GetByIdAsync(file.Id);
        fetched.Should().BeNull();
    }

    private static (FileRepository Repository, FileDbContext Context) CreateRepository()
    {
        var options = new DbContextOptionsBuilder<FileDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var context = new FileDbContext(options);
        return (new FileRepository(context), context);
    }
}
