using NSubstitute;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Abstractions;
using System.Threading;
using System.Threading.Tasks;

namespace Workflow.Engine.Infrastructure.Unit.Tests;

internal static class FileSystemSubstitute
{
    // The two exception types that make a file "unreadable", each with a distinctive message.
    internal static IEnumerable<TestCaseData> UnreadableExceptions()
    {
        yield return new TestCaseData(new IOException("disk gone")).SetName("Get_WhenReadThrowsIOException_ReturnsUnreadable");
        yield return new TestCaseData(new UnauthorizedAccessException("disk gone")).SetName("Get_WhenReadThrowsUnauthorizedAccess_ReturnsUnreadable");
    }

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
