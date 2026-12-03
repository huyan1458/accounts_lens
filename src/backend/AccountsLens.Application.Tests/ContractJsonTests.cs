using System.Text.Json;
using System.Text.Json.Serialization;
using AccountsLens.Contracts;

namespace AccountsLens.Application.Tests;

public class ContractJsonTests
{
    [Theory]
    [InlineData("OAuthAuthorized", "OAUTH_AUTHORIZED")]
    [InlineData("ApiKeyCreated", "API_KEY_CREATED")]
    [InlineData("UserNotFound", "USER_NOT_FOUND")]
    [InlineData("Success", "SUCCESS")]
    public void ScreamingSnakeCasePreservesConsecutiveUppercaseAbbreviations(string name, string expected)
    {
        Assert.Equal(expected, ScreamingSnakeCaseNamingPolicy.Instance.ConvertName(name));
    }

    [Theory]
    [InlineData(ErrorCode.InvalidCredentials, "INVALID_CREDENTIALS")]
    [InlineData(ErrorCode.AuthenticationRequired, "AUTHENTICATION_REQUIRED")]
    public void ErrorCodeSerializesAsScreamingSnakeCase(ErrorCode code, string expected)
    {
        var json = JsonSerializer.Serialize(code, ContractJson.Options);
        Assert.Equal($"\"{expected}\"", json);
        Assert.Equal(code, JsonSerializer.Deserialize<ErrorCode>(json, ContractJson.Options));
    }

    [Fact]
    public void OrdinaryContractEnumsSerializeAsCamelCase()
    {
        var json = JsonSerializer.Serialize(UserRole.PlatformAdmin, ContractJson.Options);
        Assert.Equal("\"platformAdmin\"", json);
    }

    [Fact]
    public void ExplicitEnumMemberNamesArePreserved()
    {
        // 需要 SCREAMING_SNAKE_CASE 的契约枚举在 ContractJson.Apply 中显式注册转换器；
        // 带 JsonStringEnumMemberName 显式名称的成员保留原值，不走命名策略。
        var options = new JsonSerializerOptions();
        ContractJson.Apply(options);
        options.Converters.Insert(0, new ScreamingSnakeCaseEnumConverter<NamedEnum>());

        Assert.Equal("\"custom-name\"", JsonSerializer.Serialize(NamedEnum.CustomName, options));
        Assert.Equal("\"PLAIN_VALUE\"", JsonSerializer.Serialize(NamedEnum.PlainValue, options));
    }

    [Fact]
    public void NullPropertiesAreOmitted()
    {
        var json = JsonSerializer.Serialize(new { succeed = true, data = (string?)null, traceId = "t" },
            ContractJson.Options);
        Assert.DoesNotContain("data", json);
        Assert.Contains("traceId", json);
    }

    [JsonConverter(typeof(ScreamingSnakeCaseEnumConverter<NamedEnum>))]
    private enum NamedEnum
    {
        [JsonStringEnumMemberName("custom-name")] CustomName,
        PlainValue
    }
}
