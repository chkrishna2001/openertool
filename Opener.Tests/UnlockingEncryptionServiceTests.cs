using Moq;
using Opener.Services;

namespace Opener.Tests;

public class UnlockingEncryptionServiceTests
{
    private readonly string _vault = new PortableEncryptionService("right").Encrypt("data");
    private readonly Mock<ICredentialService> _credentials = new();

    private UnlockingEncryptionService Service(params string?[] typed)
    {
        var answers = new Queue<string?>(typed);
        return new UnlockingEncryptionService(_credentials.Object, _ => answers.Count > 0 ? answers.Dequeue() : null);
    }

    [Fact]
    public void WrongTypedPassword_IsNeverSaved()
    {
        Assert.Throws<InvalidOperationException>(() => Service("a", "b", "c").Decrypt(_vault));

        _credentials.Verify(c => c.SetPassword(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void StaleSavedPassword_IsReplacedOnceTheTypedOneOpensTheVault()
    {
        _credentials.Setup(c => c.GetPassword()).Returns("stale");

        Assert.Equal("data", Service("typo", "right").Decrypt(_vault));

        _credentials.Verify(c => c.SetPassword("right"), Times.Once);
        _credentials.Verify(c => c.SetPassword(It.Is<string>(p => p != "right")), Times.Never);
    }

    [Fact]
    public void WithNobodyToAsk_TheSavedPasswordIsLeftAlone()
    {
        _credentials.Setup(c => c.GetPassword()).Returns("stale");

        var ex = Assert.Throws<InvalidOperationException>(() => Service().Decrypt(_vault));

        Assert.Contains("does not open", ex.Message);
        _credentials.Verify(c => c.SetPassword(It.IsAny<string>()), Times.Never);
        _credentials.Verify(c => c.ClearPassword(), Times.Never);
    }

    [Fact]
    public void NewVault_WithMismatchedConfirmation_SavesNothing()
    {
        Assert.Throws<InvalidOperationException>(() => Service("one", "two").Encrypt("data"));

        _credentials.Verify(c => c.SetPassword(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void CredentialScope_IsEmptyOnlyForTheNormalHome()
    {
        var profile = Path.Combine(Path.GetTempPath(), "profile");
        var sandbox = Path.Combine(Path.GetTempPath(), "sandbox");

        Assert.Equal(string.Empty, CredentialServiceFactory.ScopeFor(profile + Path.DirectorySeparatorChar, profile));
        Assert.NotEqual(string.Empty, CredentialServiceFactory.ScopeFor(sandbox, profile));
        Assert.NotEqual(CredentialServiceFactory.ScopeFor(sandbox, profile), CredentialServiceFactory.ScopeFor(sandbox + "2", profile));
    }
}
