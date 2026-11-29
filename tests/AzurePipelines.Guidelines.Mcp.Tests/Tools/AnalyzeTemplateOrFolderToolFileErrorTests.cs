using System.Text.Json;
using AzurePipelines.Guidelines.Analysis;
using AzurePipelines.Guidelines.Core;
using AzurePipelines.Guidelines.Mcp.Tools;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace AzurePipelines.Guidelines.Mcp.Tests.Tools;

public sealed class AnalyzeTemplateOrFolderToolFileErrorTests
{
    [Fact]
    public async Task AnalyzeTemplateAsync_GivenFileParsingFailure_ShouldReturnErrorAndSkipAnalysis()
    {
        // Arrange
        string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.yml");
        await File.WriteAllTextAsync(file, "steps: []");
        IPipelineParser parser = Substitute.For<IPipelineParser>();
        parser.Parse(Arg.Any<string>(), Arg.Any<string>())
            .Returns(_ => throw new PipelineParsingException("Invalid YAML structure."));
        IPipelineAnalyser analyser = Substitute.For<IPipelineAnalyser>();
        AnalyzeTemplateOrFolderTool sut = new(parser, analyser, new PipelinePathResolver(), Substitute.For<IGuidelineRepository>());

        try
        {
            // Act
            string result = await sut.AnalyzeTemplateAsync(fileOrPath: file);

            // Assert
            JsonSerializer.Deserialize<JsonElement>(result).GetProperty("error").GetString()
                .Should().Be($"Failed to parse YAML in {file}: Invalid YAML structure.");
            await analyser.DidNotReceive().AnalyseAsync(
                Arg.Any<PipelineDocument>(), Arg.Any<AnalysisOptions>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            File.Delete(file);
        }
    }
}
