using AccountsLens.Application.Auth;

namespace AccountsLens.Application.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void HashThenVerifyRoundtrips()
    {
        var hash = PasswordHasher.Hash("Passw0rd!");
        Assert.StartsWith("pbkdf2-sha256$100000$", hash);
        Assert.True(PasswordHasher.Verify("Passw0rd!", hash));
    }

    [Fact]
    public void SamePasswordProducesDifferentSalts()
    {
        Assert.NotEqual(PasswordHasher.Hash("Passw0rd!"), PasswordHasher.Hash("Passw0rd!"));
    }

    [Theory]
    [InlineData("wrong-password")]
    [InlineData("")]
    public void WrongPasswordFailsVerification(string password)
    {
        Assert.False(PasswordHasher.Verify(password, PasswordHasher.Hash("Passw0rd!")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("pbkdf2-sha256$abc$###$###")]
    [InlineData("bcrypt$100000$c2FsdA==$a2V5")]
    public void MalformedHashFailsVerification(string hash)
    {
        Assert.False(PasswordHasher.Verify("Passw0rd!", hash));
    }

    [Fact]
    public void DummyHashNeverVerifies()
    {
        Assert.False(PasswordHasher.Verify("Passw0rd!", PasswordHasher.DummyHash));
    }
}
