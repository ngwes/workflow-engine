using NSubstitute;
using System;
using System.IO.Abstractions;
using System.Threading;
using System.Threading.Tasks;

namespace Workflow.Engine.Infrastructure.Unit.Tests;

internal static class FileSystemSubstitute
{
    // A file system where the file at `path` exists but reading it fails with `exception`.
    internal static IFileSystem WhoseReadFails(string path, Exception exception)
    {
        var file = Substitute.For<IFile>();
        file.Exists(path).Returns(true);
        file.ReadAllTextAsync(path, Arg.Any<CancellationToken>()).Returns(Task.FromException<string>(exception));

        var fileSystem = Substitute.For<IFileSystem>();
        fileSystem.File.Returns(file);
        return fileSystem;
    }
}
