using Div.Common.Localization;
using Div.Files.Application.Events;
using Div.Files.Application.Models;
using Div.Files.Application.Services;
using Div.Files.Application.Settings;
using Div.Files.Domain.Entities;
using Div.Files.Domain.Interfaces;
using FluentAssertions;
using Div.Common.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Div.Common.Services.Outbox;
using Div.TestSupport;

namespace Div.Files.Tests.UnitTests;

public class TextExtractionServiceTests
{
    [Fact]
    public async Task ExtractTextToFileAsync_ShouldReturnCachedResult_WhenTextFileExists()
    {
        var ctx = CreateContext();
        var sourceFileId = Guid.NewGuid();
        var cached = new FileEntity
        {
            Id = Guid.NewGuid(),
            OriginalName = "cached.txt",
            StoredName = "cached.txt",
            BucketName = "bucket",
            MimeType = "text/plain",
            Size = 42,
            UploadedBy = Guid.NewGuid(),
            SourceFileId = sourceFileId,
            CreatedAt = ctx.Clock.UtcNowOffset
        };

        ctx.Repository.GetTextFileBySourceAsync(sourceFileId, Arg.Any<CancellationToken>())
            .Returns(cached);

        var response = await ctx.Service.ExtractTextToFileAsync(sourceFileId, Guid.NewGuid());

        response.Success.Should().BeTrue();
        response.Data.Should().BeEquivalentTo(new FileDto(
            cached.Id,
            cached.OriginalName,
            cached.Size,
            cached.MimeType,
            cached.CreatedAt));

        await ctx.Ocr.DidNotReceiveWithAnyArgs().ExtractTextFromPdfAsync(default!, default);
        await ctx.Ocr.DidNotReceiveWithAnyArgs().ExtractTextFromImageAsync(default!, default);
        ctx.Outbox.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task ExtractTextToFileAsync_ShouldReturnError_WhenOriginalFileNotFound()
    {
        var ctx = CreateContext();
        var sourceFileId = Guid.NewGuid();

        ctx.Repository.GetTextFileBySourceAsync(sourceFileId, Arg.Any<CancellationToken>())
            .Returns((FileEntity?)null);
        ctx.Repository.GetByIdAsync(sourceFileId, Arg.Any<CancellationToken>())
            .Returns((FileEntity?)null);

        var response = await ctx.Service.ExtractTextToFileAsync(sourceFileId, Guid.NewGuid());

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.FileNotFound);
    }

    [Fact]
    public async Task ExtractTextToFileAsync_ShouldFailWhenOcrReturnsEmptyText()
    {
        var ctx = CreateContext();
        var sourceFileId = Guid.NewGuid();
        var originalFile = new FileEntity
        {
            Id = sourceFileId,
            OriginalName = "scan.pdf",
            StoredName = "stored.pdf",
            BucketName = "bucket",
            MimeType = "application/pdf",
            Size = 128,
            UploadedBy = Guid.NewGuid(),
            CreatedAt = ctx.Clock.UtcNowOffset
        };

        ctx.Repository.GetTextFileBySourceAsync(sourceFileId, Arg.Any<CancellationToken>())
            .Returns((FileEntity?)null);
        ctx.Repository.GetByIdAsync(sourceFileId, Arg.Any<CancellationToken>())
            .Returns(originalFile);
        ctx.Storage.DownloadAsync(originalFile.StoredName, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<Stream>(new MemoryStream("pdf"u8.ToArray())));

        ctx.Ocr.IsPdfFormat(originalFile.MimeType).Returns(true);
        ctx.Ocr.ExtractTextFromPdfAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(string.Empty));

        var response = await ctx.Service.ExtractTextToFileAsync(sourceFileId, Guid.NewGuid());

        response.Success.Should().BeFalse();
        response.Error!.ErrorCode.Should().Be(ErrorCodes.NoTextExtracted);
        await ctx.Repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task ExtractTextToFileAsync_ShouldUploadTextFileAndPublishEvents()
    {
        var ctx = CreateContext();
        var sourceFileId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var originalFile = new FileEntity
        {
            Id = sourceFileId,
            OriginalName = "scan.pdf",
            StoredName = "stored.pdf",
            BucketName = "bucket",
            MimeType = "application/pdf",
            Size = 256,
            UploadedBy = userId,
            CreatedAt = ctx.Clock.UtcNowOffset
        };

        ctx.Repository.GetTextFileBySourceAsync(sourceFileId, Arg.Any<CancellationToken>())
            .Returns((FileEntity?)null);
        ctx.Repository.GetByIdAsync(sourceFileId, Arg.Any<CancellationToken>())
            .Returns(originalFile);
        ctx.Storage.DownloadAsync(originalFile.StoredName, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<Stream>(new MemoryStream("pdf-content"u8.ToArray())));

        ctx.Ocr.IsPdfFormat(originalFile.MimeType).Returns(true);
        ctx.Ocr.ExtractTextFromPdfAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("Recognized text"));

        string? storedTextName = null;
        ctx.Storage.UploadAsync(Arg.Any<Stream>(), Arg.Any<string>(), "text/plain", Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                storedTextName = call.ArgAt<string>(1);
                return Task.FromResult(storedTextName!);
            });

        ctx.Repository.AddAsync(Arg.Any<FileEntity>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<FileEntity>());

        ctx.Outbox.AddMessageAsync(
                Arg.Any<string>(),
                Arg.Any<FileUploadedEvent>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>())
            .Returns(Guid.NewGuid());
        ctx.Outbox.AddMessageAsync(
                Arg.Any<string>(),
                Arg.Any<TextExtractedEvent>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>())
            .Returns(Guid.NewGuid());

        var response = await ctx.Service.ExtractTextToFileAsync(sourceFileId, userId);

        response.Success.Should().BeTrue();
        response.Data!.MimeType.Should().Be("text/plain");
        response.Data.OriginalName.Should().Be("scan.txt");

        await ctx.Repository.Received().AddAsync(
            Arg.Is<FileEntity>(f =>
                f.SourceFileId == sourceFileId &&
                f.MimeType == "text/plain" &&
                f.StoredName == storedTextName),
            Arg.Any<CancellationToken>());
        await ctx.Outbox.Received().AddMessageAsync(
            "files.text",
            Arg.Any<TextExtractedEvent>(),
            userId.ToString("N"),
            null,
            null,
            Arg.Any<CancellationToken>());
    }

    private static TextExtractionContext CreateContext()
    {
        var repository = Substitute.For<IFileRepository>();
        var storage = Substitute.For<IFileStorage>();
        var outbox = Substitute.For<IOutboxService>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.BeginTransactionIfNotExistAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        unitOfWork.RollbackAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        var clock = new TestDateTimeProvider();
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

        var fileServiceLogger = Substitute.For<ILogger<FileService>>();
        var fileService = new FileService(
            repository,
            storage,
            clock,
            outbox,
            topics,
            config,
            unitOfWork,
            fileServiceLogger);

        var ocrService = Substitute.For<IOcrService>();
        var textLogger = Substitute.For<ILogger<TextExtractionService>>();
        var service = new TextExtractionService(
            fileService,
            ocrService,
            outbox,
            repository,
            topics,
            textLogger);

        return new TextExtractionContext(service, repository, storage, ocrService, outbox, clock);
    }

    private sealed record TextExtractionContext(
        TextExtractionService Service,
        IFileRepository Repository,
        IFileStorage Storage,
        IOcrService Ocr,
        IOutboxService Outbox,
        TestDateTimeProvider Clock);
}
