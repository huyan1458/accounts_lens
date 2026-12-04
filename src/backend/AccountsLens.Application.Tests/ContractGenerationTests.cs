using System.Text.Json.Serialization;
using AccountsLens.ContractGenerator;
using AccountsLens.Contracts;

namespace AccountsLens.Application.Tests;

public class ContractGenerationTests
{
    [Fact]
    public void PublicEnumsUseActualContractSerializationIncludingExplicitNamesAndAcronyms()
    {
        var files = EnumContractGenerator.Render(new[] { typeof(ErrorCode), typeof(ProbeStatus) });
        Assert.Contains("'INVALID_CREDENTIALS'", files["error-codes.generated.ts"]);
        Assert.Contains("'ready-now'", files["enums.generated.ts"]);
        Assert.Contains("'oAuthAuthorized'", files["enums.generated.ts"]);
        Assert.Contains("'urlValue'", files["enums.generated.ts"]);
        Assert.DoesNotContain("ProbeStatus", files["error-codes.generated.ts"]);
    }

    [Fact]
    public void ApostrophesInSerializedNamesAreEscapedForTypeScript()
    {
        var files = EnumContractGenerator.Render(new[] { typeof(ErrorCode), typeof(QuotedName) });
        Assert.Contains(@"'it\'s-ready'", files["enums.generated.ts"]);
    }

    [Fact]
    public void DuplicatePublicTypeNamesAreRejected()
    {
        Assert.Throws<InvalidOperationException>(() =>
            EnumContractGenerator.Render([typeof(ProbeStatus), typeof(OtherContract.ProbeStatus)]));
    }

    public static class OtherContract
    {
        public enum ProbeStatus { Ready }
    }

    public enum ProbeStatus : byte
    {
        [JsonStringEnumMemberName("ready-now")] Ready,
        OAuthAuthorized,
        URLValue
    }

    public enum QuotedName
    {
        [JsonStringEnumMemberName("it's-ready")] Ready
    }
}
