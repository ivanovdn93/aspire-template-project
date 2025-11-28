using System.Text;
using Div.Files.Application.Services;
using Div.Files.Application.Settings;
using Div.Files.Infrastructure.Data;
using Div.Files.Tests.TestInfrastructure;
using FluentAssertions;
using Div.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Div.Files.Tests.IntegrationTests;

public class FileServiceIntegrationTests
{
    [Fact]
    public async Task UploadAndDownloadFlow_ShouldPersistFileToStorageAndDb()
    {
        var ctx = CreateServiceContext();
        await using var _ = ctx.DbContext;

        var userId = Guid.NewGuid();
        using var uploadStream = new MemoryStream(Encoding.UTF8.GetBytes("hello from integration"));

        var upload = await ctx.FileService.UploadFileAsync(uploadStream, "greeting.txt", "text/plain", userId);

        upload.Success.Should().BeTrue();
        var fileId = upload.Data!.Id;

        var entity = await ctx.Repository.GetByIdAsync(fileId);
        entity.Should().NotBeNull();
        ctx.Storage.Contains(entity!.StoredName).Should().BeTrue();
        upload.Data.CreatedAt.Should().Be(ctx.Clock.UtcNowOffset);

        var download = await ctx.FileService.DownloadFileAsync(fileId);
        download.Success.Should().BeTrue();

        using var reader = new StreamReader(download.Data!.Stream, Encoding.UTF8);
        var content = await reader.ReadToEndAsync();

        content.Should().Be("hello from integration");
        ctx.Outbox.Messages.Should().ContainSingle(m => m.Topic == "files.uploaded");
    }

    [Fact]
    public async Task DeleteFile_ShouldRemoveFromDbAndStorage()
    {
        var ctx = CreateServiceContext();
        await using var _ = ctx.DbContext;

        var userId = Guid.NewGuid();
        using var uploadStream = new MemoryStream("delete-me"u8.ToArray());

        var upload = await ctx.FileService.UploadFileAsync(uploadStream, "temp.txt", "text/plain", userId);
        var fileId = upload.Data!.Id;
        var storedName = (await ctx.Repository.GetByIdAsync(fileId))!.StoredName;

        var delete = await ctx.FileService.DeleteFileAsync(fileId);

        delete.Success.Should().BeTrue();
        (await ctx.Repository.GetByIdAsync(fileId)).Should().BeNull();
        ctx.Storage.Contains(storedName).Should().BeFalse();
        ctx.Outbox.Messages.Should().Contain(m => m.Topic == "files.deleted");
    }

    private static ServiceContext CreateServiceContext()
    {
        var options = new DbContextOptionsBuilder<FileDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var dbContext = new FileDbContext(options);
        var repository = new Div.Files.Infrastructure.Data.FileRepository(dbContext);
        var storage = new InMemoryFileStorage();
        var outbox = new FakeOutboxService();
        var clock = new TestDateTimeProvider();
        var uow = new InMemoryUnitOfWork<FileDbContext>(dbContext);

        var topics = Options.Create(new FileTopicsOptions
        {
            FileUploaded = "files.uploaded",
            FileDeleted = "files.deleted",
            TextExtracted = "files.text"
        });
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MinIO:BucketName"] = "test-bucket"
            })
            .Build();

        var service = new FileService(
            repository,
            storage,
            clock,
            outbox,
            topics,
            config,
            uow,
            NullLogger<FileService>.Instance);

        return new ServiceContext(service, repository, storage, outbox, dbContext, clock);
    }

    private sealed record ServiceContext(
        FileService FileService,
        Div.Files.Infrastructure.Data.FileRepository Repository,
        InMemoryFileStorage Storage,
        FakeOutboxService Outbox,
        FileDbContext DbContext,
        TestDateTimeProvider Clock);
}
