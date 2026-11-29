using System.Text.Json;
using AzurePipelines.Guidelines.Core;
using AzurePipelines.Guidelines.Mcp.Resources;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace AzurePipelines.Guidelines.Mcp.Tests.Resources;

public sealed class GuidelineResourcesValidationTests
{
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GetGuidelinesByCategoryAsync_GivenBlankCategory_ShouldReturnRequiredError(string category)
    {
        // Arrange
        IGuidelineRepository repository = Substitute.For<IGuidelineRepository>();
        GuidelineResources sut = new(repository);

        // Act
        string result = await sut.GetGuidelinesByCategoryAsync(category);

        // Assert
        JsonSerializer.Deserialize<JsonElement>(result).GetProperty("error").GetString()
            .Should().Be("Path segment 'category' is required.");
        repository.DidNotReceive().GetByCategory(Arg.Any<GuidelineCategory>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GetGuidelineAutomationAsync_GivenBlankId_ShouldReturnRequiredError(string id)
    {
        // Arrange
        IGuidelineRepository repository = Substitute.For<IGuidelineRepository>();
        GuidelineResources sut = new(repository);

        // Act
        string result = await sut.GetGuidelineAutomationAsync(id);

        // Assert
        JsonSerializer.Deserialize<JsonElement>(result).GetProperty("error").GetString()
            .Should().Be("Path segment 'id' is required.");
        repository.DidNotReceive().FindById(Arg.Any<GuidelineId>());
    }

    [Fact]
    public async Task GetGuidelineAutomationAsync_GivenUnknownId_ShouldReturnNotFoundError()
    {
        // Arrange
        IGuidelineRepository repository = Substitute.For<IGuidelineRepository>();
        GuidelineResources sut = new(repository);

        // Act
        string result = await sut.GetGuidelineAutomationAsync("ADOG-STEPS-001");

        // Assert
        JsonSerializer.Deserialize<JsonElement>(result).GetProperty("error").GetString()
            .Should().Be("Guideline 'ADOG-STEPS-001' not found.");
    }

    [Fact]
    public async Task GetGuidelineAutomationAsync_GivenNoMetadataProvider_ShouldReturnDefaultMetadata()
    {
        // Arrange
        GuidelineId id = new("ADOG-STEPS-001");
        IGuidelineRepository repository = Substitute.For<IGuidelineRepository>();
        repository.FindById(id).Returns(new GuidelineDefinition(
            id, GuidelineCategory.Steps, GuidelineSeverity.Do, "Title", "Description", null, [], [], null, []));
        GuidelineResources sut = new(repository);

        // Act
        string result = await sut.GetGuidelineAutomationAsync(id.Value);

        // Assert
        JsonElement payload = JsonSerializer.Deserialize<JsonElement>(result);
        payload.GetProperty("guidelineId").GetString().Should().Be(id.Value);
        payload.GetProperty("automationStatus").GetString().Should().Be("notautomatable");
        payload.GetProperty("automationReason").GetString().Should().Be("No local automation metadata is available.");
    }
}
