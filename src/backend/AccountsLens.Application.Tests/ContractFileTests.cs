using System.Diagnostics;
using System.Text;
using AccountsLens.ContractGenerator;

namespace AccountsLens.Application.Tests;

public sealed class ContractFileTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [Theory]
    [InlineData("enums.generated.ts", "bom")]
    [InlineData("error-codes.generated.ts", "utf16")]
    [InlineData("enums.generated.ts", "crlf")]
    [InlineData("error-codes.generated.ts", "stale")]
    public async Task CheckRejectsNonCanonicalBytesWithoutWritingAndGenerateRepairsThem(string name, string change)
    {
        await RunAsync(check: false, expectedExit: 0);
        var path = Path.Combine(_directory.FullName, name);
        var canonical = await File.ReadAllBytesAsync(path);
        var text = Encoding.UTF8.GetString(canonical);
        Assert.DoesNotContain('\r', text);
        Assert.False(text.StartsWith('\uFEFF'));

        byte[] changed = change switch
        {
            "bom" => [.. Encoding.UTF8.GetPreamble(), .. canonical],
            "utf16" => [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(text)],
            "crlf" => Encoding.UTF8.GetBytes(text.Replace("\n", "\r\n")),
            "stale" => [.. canonical, (byte)' '],
            _ => throw new ArgumentOutOfRangeException(nameof(change))
        };
        await File.WriteAllBytesAsync(path, changed);

        await RunAsync(check: true, expectedExit: 1);
        Assert.Equal(changed, await File.ReadAllBytesAsync(path));
        await RunAsync(check: false, expectedExit: 0);
        Assert.Equal(canonical, await File.ReadAllBytesAsync(path));
        await RunAsync(check: true, expectedExit: 0);
    }

    [Fact]
    public async Task CheckLeavesMissingFilesAbsentAndRepeatedGenerationPreservesTimestamps()
    {
        await RunAsync(check: true, expectedExit: 1);
        Assert.Empty(_directory.GetFiles());
        await RunAsync(check: false, expectedExit: 0);
        var files = _directory.GetFiles("*.generated.ts");
        Assert.Equal(2, files.Length);
        var timestamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        foreach (var file in files)
        {
            File.SetLastWriteTimeUtc(file.FullName, timestamp);
        }

        await RunAsync(check: true, expectedExit: 0);
        await RunAsync(check: false, expectedExit: 0);
        Assert.All(files, file => Assert.Equal(timestamp, File.GetLastWriteTimeUtc(file.FullName)));
    }

    private async Task RunAsync(bool check, int expectedExit)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { typeof(EnumContractGenerator).Assembly.Location, _directory.FullName },
            RedirectStandardError = true
        };
        if (check)
        {
            start.ArgumentList.Add("--check");
        }

        using var process = Process.Start(start)!;
        var error = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.Equal(expectedExit, process.ExitCode);
        if (expectedExit == 1)
        {
            Assert.Contains("pnpm contracts:generate", error);
        }
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
