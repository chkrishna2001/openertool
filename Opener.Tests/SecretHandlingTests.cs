using System;
using System.IO;
using Opener.Services;
using Xunit;

namespace Opener.Tests;

public class SmtpEncryptionTests
{
    [Theory]
    [InlineData("smtp.example.test", false, false, true)]
    [InlineData("192.168.1.10", false, false, true)]
    [InlineData("smtp.example.test", false, true, false)]
    [InlineData("localhost", false, false, false)]
    [InlineData("127.0.0.1", false, false, false)]
    [InlineData("[::1]", false, false, false)]
    [InlineData("localhost", true, false, true)]
    public void UseTls_EncryptsUnlessOptedOutOrLocal(string server, bool sslRequested, bool noSsl, bool expected)
    {
        Assert.Equal(expected, EmailService.UseTls(server, sslRequested, noSsl));
    }
}

public class IcsFileTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("opener-ics-test-").FullName;

    [Fact]
    public void DeleteOldIcsFiles_RemovesOnlyOldFilesAndEmptyFolders()
    {
        var old = Make("opener-ics-old", "a.ics", DateTime.UtcNow.AddDays(-2));
        var recent = Make("opener-ics-new", "b.ics", DateTime.UtcNow);
        var unrelated = Make("other", "c.ics", DateTime.UtcNow.AddDays(-2));

        CalendarService.DeleteOldIcsFiles(_root, DateTime.UtcNow.AddDays(-1));

        Assert.False(Directory.Exists(Path.GetDirectoryName(old)));
        Assert.True(File.Exists(recent));
        Assert.True(File.Exists(unrelated));
    }

    [Fact]
    public void WriteIcsFile_UsesAFolderOfItsOwn()
    {
        var path = CalendarService.WriteIcsFile("BEGIN:VCALENDAR");
        try
        {
            Assert.StartsWith("opener-ics-", new DirectoryInfo(Path.GetDirectoryName(path)!).Name);
            Assert.Equal("BEGIN:VCALENDAR", File.ReadAllText(path));
            if (!OperatingSystem.IsWindows())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                    File.GetUnixFileMode(Path.GetDirectoryName(path)!));
            }
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, true);
        }
    }

    private string Make(string folder, string file, DateTime written)
    {
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, folder)).FullName, file);
        File.WriteAllText(path, "x");
        File.SetLastWriteTimeUtc(path, written);
        return path;
    }

    public void Dispose() => Directory.Delete(_root, true);
}
