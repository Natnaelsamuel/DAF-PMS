using System.Security.Cryptography;
using DafPms.Modules.Platform.Data;
using DafPms.Modules.Platform.Domain;

namespace DafPms.Unit;

public class SignInTests
{
    [Fact]
    public async Task DevelopmentPickupWritesOnlyTheCodeAndIsDisabledElsewhere()
    {
        var root = Directory.CreateTempSubdirectory();
        var ct = TestContext.Current.CancellationToken;
        try
        {
            var disabled = new LocalCodes(false, root.FullName);
            var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            var email = $"{Guid.NewGuid():N}@example.invalid";
            Assert.False(disabled.Available);
            await Assert.ThrowsAsync<InvalidOperationException>(() => disabled.DeliverAsync(email, code, true, ct));
            Assert.Empty(root.GetFileSystemInfos());

            var pickup = new LocalCodes(true, root.FullName);
            await pickup.DeliverAsync(email, code, true, ct);
            await pickup.DeliverAsync(email, code, false, ct);
            var files = new DirectoryInfo(Path.Combine(root.FullName, "DAF-PMS", "pickup"));
            foreach (var prefix in new[] { "verify", "reset" })
            {
                var file = Assert.Single(files.GetFiles($"{prefix}-*.txt"));
                Assert.DoesNotContain(email, file.Name);
                Assert.True(code == await File.ReadAllTextAsync(file.FullName, ct));
            }
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void ChallengeCannotOutliveItsSecurityStampOrBeUsedForAnotherPurpose()
    {
        var now = DateTimeOffset.UtcNow;
        var challenge = new EmailChallenge(Guid.NewGuid());
        var digest = RandomNumberGenerator.GetBytes(32);
        var stamp = Guid.NewGuid().ToString();
        challenge.Issue(Purpose.Recover, stamp, digest, now.AddMinutes(5), 3);
        Assert.False(challenge.Consume(Purpose.Verify, stamp, digest, now));
        Assert.False(challenge.Consume(Purpose.Recover, Guid.NewGuid().ToString(), digest, now));
        Assert.True(challenge.Consume(Purpose.Recover, stamp, digest, now));
        Assert.False(challenge.Consume(Purpose.Recover, stamp, digest, now));
    }
}
