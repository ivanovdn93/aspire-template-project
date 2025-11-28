using Div.Common.Infrastructure;
using Div.Common.Localization;
using Div.Common.Services.Outbox;
using Div.Files.Application.Events;
using Div.Files.Application.Models;
using Div.Files.Application.Services;
using Div.Files.Application.Settings;
using Div.Files.Domain.Entities;
using Div.Files.Domain.Exceptions;
using Div.Files.Domain.Interfaces;
using Div.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Div.Files.Tests.UnitTests;

public class FileServiceTests
{
    private static (FileService Service, IFileRepository Repository, IFileStorage Storage, IUnitOfWork Uow, IOutboxService Outbox, TestDateTimeProvider Clock)
        CreateContext()
    {
        var repository = Substitute.For<IFileRepository>();
        var storage = Substitute.For<IFileStorage>();
        var outbox = Substitute.For<IOutboxService>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.BeginTransactionIfNotExistAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        unitOfWork.RollbackAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        var clock = new TestDateTimeProvider();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MinIO:BucketName"] = "test-bucket"
            })
            .Build();

        var topics = Options.Create(new FileTopicsOptions
        {
            FileUploaded = "files.uploaded",
            FileDeleted = "files.deleted",
            TextExtracted = "files.text"
        });

        var logger = Substitute.For<ILogger<FileService>>();

        var service = new FileService(
            repository,
            storage,
            clock,
            outbox,
            topics,
            config,
            unitOfWork,
            logger);

        return (service, repository, storage, unitOfWork, outbox, clock);
    }

    [Fact]
    public async Task UploadFileAsync_ShouldReturnInvalidFile_WhenStreamEmpty()
    {
        var (service, repository, storage, _, _, _) = CreateContext();
        var userId = Guid.NewGuid();

        await using var stream = new MemoryStream(Array.Empty<byte>());
        var response = await service.UploadFileAsync(stream, "empty.txt", "text/plain", userId);

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.InvalidFile);
        await storage.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, default);
        await repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task UploadFileAsync_ShouldReturnInvalidFile_WhenMimeDoesNotMatchExtension()
    {
        var (service, repository, storage, _, _, _) = CreateContext();
        var userId = Guid.NewGuid();

        await using var stream = new MemoryStream("data"u8.ToArray());
        var response = await service.UploadFileAsync(stream, "image.png", "application/pdf", userId);

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.InvalidFile);
        await storage.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, default);
        await repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task UploadFileAsync_ShouldPersistFileAndPublishEvent()
    {
        var (service, repository, storage, unitOfWork, outbox, clock) = CreateContext();
        var userId = Guid.NewGuid();
        var uploadedAt = new DateTimeOffset(2024, 5, 10, 12, 0, 0, TimeSpan.Zero);
        clock.UtcNowOffset = uploadedAt;

        repository.AddAsync(Arg.Any<FileEntity>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<FileEntity>());
        outbox.AddMessageAsync(
                Arg.Any<string>(),
                Arg.Any<FileUploadedEvent>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>())
            .Returns(Guid.NewGuid());

        string? storedName = null;
        storage.UploadAsync(Arg.Any<Stream>(), Arg.Any<string>(), "image/png", Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                storedName = call.ArgAt<string>(1);
                return Task.FromResult(storedName!);
            });

        await using var stream = new MemoryStream(new byte[] { 1, 2, 3, 4 });
        var response = await service.UploadFileAsync(stream, "pic.png", "image/png", userId);

        response.Success.Should().BeTrue();
        response.Data!.OriginalName.Should().Be("pic.png");
        response.Data.CreatedAt.Should().Be(uploadedAt);

        await unitOfWork.Received(1).BeginTransactionIfNotExistAsync(Arg.Any<CancellationToken>());
        await storage.Received(1).UploadAsync(stream, storedName!, "image/png", Arg.Any<CancellationToken>());
        await repository.Received(1).AddAsync(
            Arg.Is<FileEntity>(f =>
                f.StoredName == storedName &&
                f.BucketName == "test-bucket" &&
                f.UploadedBy == userId &&
                f.Size == stream.Length),
            Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        await outbox.Received(1).AddMessageAsync(
            "files.uploaded",
            Arg.Any<FileUploadedEvent>(),
            userId.ToString("N"),
            null,
            null,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadFileAsync_ShouldRollbackAndCleanup_WhenRepositoryThrows()
    {
        var (service, repository, storage, unitOfWork, _, _) = CreateContext();
        var userId = Guid.NewGuid();

        string? storedName = null;
        storage.UploadAsync(Arg.Any<Stream>(), Arg.Any<string>(), "text/plain", Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                storedName = call.ArgAt<string>(1);
                return Task.FromResult(storedName!);
            });

        repository.AddAsync(Arg.Any<FileEntity>(), Arg.Any<CancellationToken>())
            .Returns<Task<FileEntity>>(_ => throw new Exception("db error"));

        await using var stream = new MemoryStream("hello"u8.ToArray());
        var response = await service.UploadFileAsync(stream, "note.txt", "text/plain", userId);

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.UploadError);
        await unitOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await storage.Received(1).DeleteAsync(storedName!, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DownloadFileAsync_ShouldReturnNotFound_WhenEntityMissing()
    {
        var (service, repository, _, _, _, _) = CreateContext();

        repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((FileEntity?)null);

        var response = await service.DownloadFileAsync(Guid.NewGuid());

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.FileNotFound);
    }
}
