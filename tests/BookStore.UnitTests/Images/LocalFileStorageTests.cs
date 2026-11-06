using BookStore.Infrastructure.Storage;
using FluentAssertions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace BookStore.UnitTests.Images;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bookstore-unit-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    private LocalFileStorage Create(string configuredPath)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.ContentRootPath.Returns(Path.GetTempPath());
        var options = Options.Create(new StorageOptions { Local = new LocalStorageOptions { Path = configuredPath } });
        return new LocalFileStorage(options, environment);
    }

    [Fact]
    public async Task SaveAsync_RootConfiguredWithTrailingSeparator_Works()
    {
        var storage = Create(_root + Path.DirectorySeparatorChar);

        var url = await storage.SaveAsync("books/a.webp", new MemoryStream([1, 2, 3]), "image/webp", CancellationToken.None);

        url.Should().Be("/uploads/books/a.webp");
        File.Exists(Path.Combine(_root, "books", "a.webp")).Should().BeTrue();
        await storage.DeleteAsync(url, CancellationToken.None);
        File.Exists(Path.Combine(_root, "books", "a.webp")).Should().BeFalse();
    }

    [Fact]
    public async Task SaveAsync_PathTraversal_IsRejected()
    {
        var storage = Create(_root);

        var act = () => storage.SaveAsync("../escape.webp", new MemoryStream([1]), "image/webp", CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task SaveAsync_WhenStreamFailsMidway_RemovesPartialFile()
    {
        var storage = Create(_root);

        var act = () => storage.SaveAsync("books/partial.webp", new FailingStream(), "image/webp", CancellationToken.None);

        await act.Should().ThrowAsync<IOException>();
        File.Exists(Path.Combine(_root, "books", "partial.webp")).Should().BeFalse();
    }

    private sealed class FailingStream : Stream
    {
        private bool _first = true;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_first)
                throw new IOException("disk error");
            _first = false;
            buffer.Span[..4].Fill(7);
            return ValueTask.FromResult(4);
        }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
